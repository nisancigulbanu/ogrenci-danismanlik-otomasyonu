using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OgrenciDanismanlik.Application.Obis;
using OgrenciDanismanlik.Infrastructure.Obis.Http;
using OgrenciDanismanlik.Infrastructure.Persistence;

namespace OgrenciDanismanlik.Infrastructure.Obis;

/// <summary>OBİS servisine o an kullanılan bağlantı. BaseUri boşsa adres tanımlı değildir.</summary>
public sealed record ObisConnection(
    Uri? BaseUri, string? ApiKey, IReadOnlyList<string> DepartmentCodes, int RequestDelayMilliseconds, int TimeoutSeconds,
    IReadOnlyDictionary<string, string> DepartmentHeads);

/// <summary>Geçerli bağlantıyı çözer (HttpObisDataSource ve HttpObisAuthenticator her istekte sorar).</summary>
public interface IObisConnectionProvider
{
    Task<ObisConnection> GetAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Öncelik: panelde kaydedilen ayar (ObisConnectionSettings) → geliştirmede giriş ekranında seçili kaynak
/// (Obis:SourceSwitch) → ayar dosyası (Obis:Http, Obis:DepartmentCodes). Her kaynağın kendi veritabanı olduğu için
/// geliştirmede panel ayarı yalnızca seçili kaynağın veritabanında geçerlidir. Bölüm başkanı ayarı panelde değildir.
/// Satır her çağrıda okunur (tek satır, birincil anahtarla); kaydedilen değişiklik hemen geçerli olur.
/// </summary>
public sealed class ObisConnectionProvider(
    AppDbContext db, IOptionsMonitor<ObisOptions> options, IObisSourceSelector selector, ISecretProtector protector,
    ILogger<ObisConnectionProvider> logger) : IObisConnectionProvider
{
    public async Task<ObisConnection> GetAsync(CancellationToken cancellationToken = default)
    {
        var settings = options.CurrentValue;
        var selected = selector.Current;
        var heads = selected is { DepartmentHeads.Count: > 0 } ? selected.DepartmentHeads : settings.DepartmentHeads;

        var saved = await db.ObisConnectionSettings.AsNoTracking().SingleOrDefaultAsync(cancellationToken);
        if (saved is not null)
        {
            string? apiKey = null;
            if (saved.ApiKeyProtected is { } protectedKey && (apiKey = protector.Unprotect(protectedKey)) is null)
            {
                // Anahtar halkası değişmişse (ör. sunucu taşındı) anahtar çözülemez: panelden yeniden girilmeli
                logger.LogWarning("OBİS API anahtarı çözülemedi; panelden yeniden girilmesi gerekiyor.");
            }
            return new ObisConnection(ObisConnectionRules.ToBaseUri(saved.BaseUrl), apiKey,
                saved.DepartmentCodes.Split(',', StringSplitOptions.RemoveEmptyEntries), saved.RequestDelayMilliseconds,
                saved.TimeoutSeconds, heads);
        }

        var baseUrl = selected?.BaseUrl ?? settings.Http.BaseUrl;
        var codes = selected is { DepartmentCodes.Count: > 0 } ? selected.DepartmentCodes : settings.DepartmentCodes;
        return new ObisConnection(
            Uri.TryCreate(baseUrl, UriKind.Absolute, out _) ? ObisConnectionRules.ToBaseUri(baseUrl!) : null,
            string.IsNullOrEmpty(settings.Http.ApiKey) ? null : settings.Http.ApiKey,
            ObisConnectionRules.NormalizeDepartmentCodes(codes),
            Math.Max(0, selected?.RequestDelayMilliseconds ?? settings.Http.RequestDelayMilliseconds),
            Math.Max(1, settings.Http.TimeoutSeconds),
            heads);
    }
}

/// <summary>Panelin ayar dosyasından okuduğu bilgiler.</summary>
public sealed class ObisConnectionEnvironment(IOptionsMonitor<ObisOptions> options, IObisSourceSelector selector) : IObisConnectionEnvironment
{
    public IReadOnlyList<string> AllowedHosts =>
        options.CurrentValue.AllowedHosts.Where(h => !string.IsNullOrWhiteSpace(h)).Select(h => h.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    public ObisConnectionValues FileDefaults
    {
        get
        {
            var settings = options.CurrentValue;
            var selected = selector.Current;
            var codes = selected is { DepartmentCodes.Count: > 0 } ? selected.DepartmentCodes : settings.DepartmentCodes;
            return new ObisConnectionValues(
                (selected?.BaseUrl ?? settings.Http.BaseUrl ?? "").TrimEnd('/'),
                ObisConnectionRules.NormalizeDepartmentCodes(codes),
                Math.Max(0, selected?.RequestDelayMilliseconds ?? settings.Http.RequestDelayMilliseconds),
                Math.Max(1, settings.Http.TimeoutSeconds),
                !string.IsNullOrEmpty(settings.Http.ApiKey));
        }
    }

    public string DataSource => options.CurrentValue.Source;

    public string? DevSourceLabel => selector.Current?.Label;

    public string? FileApiKey => string.IsNullOrEmpty(options.CurrentValue.Http.ApiKey) ? null : options.CurrentValue.Http.ApiKey;
}

/// <summary>API anahtarını ASP.NET Data Protection ile şifreler (anahtar halkası üretimde kalıcı bir klasörde tutulmalı).</summary>
public sealed class DataProtectionSecretProtector(IDataProtectionProvider provider) : ISecretProtector
{
    private readonly IDataProtector protector = provider.CreateProtector("OgrenciDanismanlik.ObisConnection.ApiKey");

    public string Protect(string plainText) => protector.Protect(plainText);

    public string? Unprotect(string protectedText)
    {
        try
        {
            return protector.Unprotect(protectedText);
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return null;
        }
    }
}

/// <summary>"Bağlantıyı sına": servisin "health" ucuna tek GET isteği. Şifre ya da kişi verisi gönderilmez.</summary>
public sealed class ObisConnectionTester(IHttpClientFactory httpClientFactory) : IObisConnectionTester
{
    public const string HttpClientName = "ObisConnectionTest";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    public async Task<ObisConnectionTestResult> TestAsync(Uri baseUri, string? apiKey, int timeoutSeconds, CancellationToken cancellationToken = default)
    {
        var http = httpClientFactory.CreateClient(HttpClientName);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(baseUri, "health"));
        if (!string.IsNullOrEmpty(apiKey))
        {
            request.Headers.Add(HttpObisDataSource.ApiKeyHeader, apiKey);
        }

        var watch = Stopwatch.StartNew();
        try
        {
            using var response = await http.SendAsync(request, timeout.Token);
            var elapsed = watch.ElapsedMilliseconds;
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                return Fail("Servis isteği reddetti: API anahtarı eksik veya hatalı.", elapsed);
            }
            if (!response.IsSuccessStatusCode)
            {
                return Fail($"Servis hata döndürdü: HTTP {(int)response.StatusCode}.", elapsed);
            }
            var body = await response.Content.ReadFromJsonAsync<HealthDto>(Json, timeout.Token);
            return new ObisConnectionTestResult(true,
                body?.Durum is { Length: > 0 } durum ? $"Bağlantı kuruldu; servis durumu: {durum}." : "Bağlantı kuruldu.",
                body?.Surum, body?.KayitSayilari, elapsed);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Fail($"Servis {timeoutSeconds} saniye içinde yanıt vermedi.", watch.ElapsedMilliseconds);
        }
        catch (HttpRequestException ex)
        {
            return Fail($"Servise ulaşılamadı: {ex.Message}", watch.ElapsedMilliseconds);
        }
        catch (JsonException)
        {
            return Fail("Servis yanıt verdi ama yanıtı okunamadı; adres OBİS servisinin kök adresi mi?", watch.ElapsedMilliseconds);
        }
    }

    private static ObisConnectionTestResult Fail(string message, long elapsed) => new(false, message, null, null, elapsed);

    private sealed record HealthDto(string? Durum, string? Surum, Dictionary<string, int>? KayitSayilari);
}
