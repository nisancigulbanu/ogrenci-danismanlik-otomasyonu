using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OgrenciDanismanlik.Application.Obis;
using OgrenciDanismanlik.Domain.Enums;
using OgrenciDanismanlik.Infrastructure.Persistence;

namespace OgrenciDanismanlik.Infrastructure.Obis;

/// <summary>
/// "Obis:SourceSwitch" (YALNIZCA GELİŞTİRME VE DENEME): OBİS verisinin hangi servisten okunacağı çalışırken seçilir;
/// ör. sahte OBİS servisi (ObisMock) ya da okulun test servisi. Her kaynağın kendi veritabanı vardır; kaynak değişince
/// uygulama o kaynağın veritabanına geçer, böylece iki kaynağın kişileri birbirine karışmaz ve senkronizasyon birinin
/// verisini diğeriyle ezmez. Yalnızca <c>Obis:Source = Http</c> iken çalışır (testlerdeki <c>Fake</c> kaynağı etkilenmez).
/// </summary>
public class ObisSourceSwitchOptions
{
    public bool Enabled { get; set; }

    /// <summary>Uygulama açılırken seçili kaynak (Options içindeki anahtar).</summary>
    public string? Default { get; set; }

    /// <summary>Seçilebilir kaynaklar: anahtar → ayarlar (ör. "Mock", "School").</summary>
    public Dictionary<string, ObisSourceOption> Options { get; set; } = [];
}

/// <summary>Seçilebilir bir OBİS kaynağı.</summary>
public class ObisSourceOption
{
    /// <summary>Giriş ekranında görünen ad.</summary>
    public string Label { get; set; } = "";

    /// <summary>Servisin kök adresi (ör. http://localhost:5250/testapi, https://tf.selcuk.edu.tr/testapi).</summary>
    public string BaseUrl { get; set; } = "";

    /// <summary>Bu kaynağın verisinin tutulduğu veritabanı adı (ConnectionStrings:Default'taki sunucuda). Boşsa varsayılan veritabanı.</summary>
    public string? Database { get; set; }

    /// <summary>Bu kaynakta verisi çekilecek birim kodları. Boşsa Obis:DepartmentCodes.</summary>
    public List<string> DepartmentCodes { get; set; } = [];

    /// <summary>Senkronizasyonda iki istek arasındaki bekleme (ms). Boşsa Obis:Http:RequestDelayMilliseconds.</summary>
    public int? RequestDelayMilliseconds { get; set; }

    /// <summary>
    /// Bölüm başkanını elle belirleme: birim kodu → başkanın e-postası (ya da "@" öncesi); o bölümün danışmanlarından biri
    /// olmalıdır. Boşsa Obis:DepartmentHeads, o da boşsa servisin "ayarlar" ucundaki başkan.
    /// </summary>
    public Dictionary<string, string> DepartmentHeads { get; set; } = [];
}

/// <summary>Seçili OBİS kaynağı. Seçim bellekte tutulur (tek sunucu, geliştirme); uygulama yeniden başlayınca varsayılana döner.</summary>
public interface IObisSourceSelector
{
    /// <summary>Kaynak seçimi açık mı (Obis:SourceSwitch:Enabled ve Obis:Source = Http)?</summary>
    bool Enabled { get; }

    /// <summary>Seçili kaynağın anahtarı; seçim kapalıysa null.</summary>
    string? CurrentKey { get; }

    /// <summary>Seçili kaynağın ayarları; seçim kapalıysa null.</summary>
    ObisSourceOption? Current { get; }

    IReadOnlyDictionary<string, ObisSourceOption> Options { get; }

    void Select(string key);

    /// <summary>Seçili kaynağın veritabanına giden bağlantı dizesi (seçim kapalıysa verilen dize olduğu gibi).</summary>
    string ResolveConnectionString(string baseConnectionString);

    /// <summary>Seçili kaynağın tam adresi (sonda "/"); seçim kapalıysa null (HttpClient'ın kendi adresi kullanılır).</summary>
    Uri? BaseUri { get; }
}

public sealed class ObisSourceSelector : IObisSourceSelector
{
    private readonly ObisSourceSwitchOptions settings;
    private volatile string? current;

    public ObisSourceSelector(IOptions<ObisOptions> options)
    {
        var obis = options.Value;
        settings = obis.SourceSwitch;
        Enabled = settings.Enabled && obis.Source == "Http" && settings.Options.Count > 0;
        if (!Enabled)
        {
            return;
        }
        foreach (var (key, option) in settings.Options)
        {
            if (!Uri.TryCreate(option.BaseUrl, UriKind.Absolute, out _))
            {
                throw new InvalidOperationException($"Obis:SourceSwitch:Options:{key}:BaseUrl eksik veya geçersiz.");
            }
        }
        current = settings.Default is { } d && settings.Options.ContainsKey(d) ? d : settings.Options.Keys.First();
    }

    public bool Enabled { get; }

    public string? CurrentKey => Enabled ? current : null;

    public ObisSourceOption? Current => CurrentKey is { } key ? settings.Options[key] : null;

    public IReadOnlyDictionary<string, ObisSourceOption> Options => settings.Options;

    public void Select(string key)
    {
        if (!Enabled)
        {
            throw new InvalidOperationException("OBİS kaynağı seçimi kapalı.");
        }
        if (!settings.Options.ContainsKey(key))
        {
            throw new ArgumentException($"Bilinmeyen OBİS kaynağı: {key}.", nameof(key));
        }
        current = key;
    }

    public string ResolveConnectionString(string baseConnectionString) =>
        Current?.Database is { Length: > 0 } database
            ? new SqlConnectionStringBuilder(baseConnectionString) { InitialCatalog = database }.ConnectionString
            : baseConnectionString;

    public Uri? BaseUri => Current is { } option ? new Uri(option.BaseUrl.TrimEnd('/') + "/") : null;
}

/// <summary>Kaynak değiştirme / hazırlama sonucu (giriş ekranında gösterilir; kişi bilgisi içermez).</summary>
public sealed record ObisSourceStatus(string Key, string Label, bool Ready, int Students, string? Message);

/// <summary>
/// Kaynağı seçer ve o kaynağın veritabanını kullanıma hazırlar: migration'ları uygular, veritabanı boşsa OBİS
/// senkronizasyonunu bir kez çalıştırır (okul servisine ilk geçişte istekler burada gider). Aynı anda tek geçiş yapılır.
/// </summary>
public sealed class ObisSourceSwitcher(
    IObisSourceSelector selector, IServiceScopeFactory scopes, ILogger<ObisSourceSwitcher> logger)
{
    private readonly SemaphoreSlim gate = new(1, 1);

    public async Task<ObisSourceStatus> SwitchAsync(string key, CancellationToken cancellationToken = default)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            selector.Select(key);
            logger.LogInformation("OBİS kaynağı değişti: {Source}.", key);
            return await PrepareLockedAsync(cancellationToken);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>Seçili kaynağın veritabanını hazırlar (açılışta ve geçişte).</summary>
    public async Task<ObisSourceStatus> PrepareCurrentAsync(CancellationToken cancellationToken = default)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            return await PrepareLockedAsync(cancellationToken);
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task<ObisSourceStatus> GetStatusAsync(CancellationToken cancellationToken = default)
    {
        var (key, option) = (selector.CurrentKey!, selector.Current!);
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if (!await db.Database.CanConnectAsync(cancellationToken) || (await db.Database.GetPendingMigrationsAsync(cancellationToken)).Any())
        {
            return new ObisSourceStatus(key, option.Label, false, 0, "Veritabanı hazır değil.");
        }
        var students = await db.Students.CountAsync(s => s.IsActive, cancellationToken);
        return new ObisSourceStatus(key, option.Label, students > 0, students, null);
    }

    private async Task<ObisSourceStatus> PrepareLockedAsync(CancellationToken cancellationToken)
    {
        var (key, option) = (selector.CurrentKey!, selector.Current!);
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await db.Database.MigrateAsync(cancellationToken);
        if (!await db.Students.AnyAsync(cancellationToken))
        {
            logger.LogInformation("{Source} veritabanı boş; OBİS senkronizasyonu çalıştırılıyor ({BaseUrl}).", key, option.BaseUrl);
            // İlk kurulum: tüm atamalar "yeni" görünür; bildirim üretilmez
            var result = await scope.ServiceProvider.GetRequiredService<IObisSyncService>()
                .RunAsync(SyncTrigger.Startup, notify: false, cancellationToken: cancellationToken);
            if (!result.Succeeded)
            {
                return new ObisSourceStatus(key, option.Label, false, 0, result.ErrorMessage);
            }
        }
        var students = await db.Students.CountAsync(s => s.IsActive, cancellationToken);
        return new ObisSourceStatus(key, option.Label, students > 0, students, null);
    }
}
