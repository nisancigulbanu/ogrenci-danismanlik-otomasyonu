using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using OgrenciDanismanlik.Application.Auth;

namespace OgrenciDanismanlik.Infrastructure.Obis.Http;

/// <summary>
/// Şifreyi OBİS hesap doğrulama ucuna (POST hesap/dogrula, okulun test servisinin sözleşmesi) gönderir; yanıt yalnızca
/// doğru/yanlıştır ("dogrulandi"). Şifre adres satırında değil JSON gövdede gider; hiçbir yere yazılmaz ve loglanmaz.
/// Servise ulaşılamazsa "şifre yanlış" denmez, ayrı bir hata fırlatılır.
/// </summary>
public sealed class HttpObisAuthenticator(
    HttpClient http, IObisSourceSelector? selector = null, IObisConnectionProvider? connection = null) : IObisAuthenticator
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    public async Task<bool> VerifyAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        // Adres: panel ayarı / geliştirmede seçili kaynak / ayar dosyası (sağlayıcı); sağlayıcı yoksa HttpClient'ın adresi
        var resolved = connection is null ? null : await connection.GetAsync(cancellationToken);
        var baseUri = resolved?.BaseUri ?? selector?.BaseUri;
        if (baseUri is null && http.BaseAddress is null)
        {
            throw new ObisAuthenticationUnavailableException("OBİS servis adresi tanımlı değil.");
        }
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        if (resolved is { TimeoutSeconds: > 0 })
        {
            timeout.CancelAfter(TimeSpan.FromSeconds(resolved.TimeoutSeconds));
        }
        using var request = new HttpRequestMessage(HttpMethod.Post,
            baseUri is null ? new Uri("hesap/dogrula", UriKind.Relative) : new Uri(baseUri, "hesap/dogrula"))
        {
            Content = JsonContent.Create(new VerifyRequest(email, password), options: Json)
        };
        if (!string.IsNullOrEmpty(resolved?.ApiKey))
        {
            request.Headers.Add(HttpObisDataSource.ApiKeyHeader, resolved.ApiKey);
        }
        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, timeout.Token);
        }
        catch (HttpRequestException ex)
        {
            throw new ObisAuthenticationUnavailableException("OBİS kimlik doğrulama servisine ulaşılamadı.", ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ObisAuthenticationUnavailableException("OBİS kimlik doğrulama servisi zamanında yanıt vermedi.", ex);
        }

        using (response)
        {
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                throw new ObisAuthenticationUnavailableException("OBİS servisi isteği reddetti: servis anahtarı (OBİS bağlantı ayarları) eksik veya hatalı.");
            }
            if (!response.IsSuccessStatusCode)
            {
                throw new ObisAuthenticationUnavailableException($"OBİS kimlik doğrulama servisi hata döndürdü: HTTP {(int)response.StatusCode}.");
            }
            try
            {
                var body = await response.Content.ReadFromJsonAsync<VerifyResponse>(Json, cancellationToken);
                return body?.Dogrulandi ?? throw new ObisAuthenticationUnavailableException("OBİS kimlik doğrulama servisi boş yanıt döndürdü.");
            }
            catch (JsonException ex)
            {
                throw new ObisAuthenticationUnavailableException("OBİS kimlik doğrulama yanıtı okunamadı.", ex);
            }
        }
    }

    private sealed record VerifyRequest(string Eposta, string Sifre);

    private sealed record VerifyResponse(string? Eposta, bool? Dogrulandi);
}
