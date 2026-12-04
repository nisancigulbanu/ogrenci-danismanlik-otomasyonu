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
public sealed class HttpObisAuthenticator(HttpClient http, IObisSourceSelector? selector = null) : IObisAuthenticator
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    public async Task<bool> VerifyAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        HttpResponseMessage response;
        try
        {
            // Geliştirmede seçili kaynağa (Obis:SourceSwitch) gider; seçim kapalıysa HttpClient'ın adresine
            var target = selector?.BaseUri is { } baseUri ? new Uri(baseUri, "hesap/dogrula") : new Uri("hesap/dogrula", UriKind.Relative);
            response = await http.PostAsJsonAsync(target, new VerifyRequest(email, password), Json, cancellationToken);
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
                throw new ObisAuthenticationUnavailableException("OBİS servisi isteği reddetti: servis anahtarı (Obis:Http:ApiKey) eksik veya hatalı.");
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
