using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using OgrenciDanismanlik.Application.Auth;

namespace OgrenciDanismanlik.Infrastructure.Obis.Http;

/// <summary>
/// Şifreyi OBİS kimlik doğrulama ucuna (POST api/auth/verify) gönderir; yanıt yalnızca doğru/yanlıştır.
/// Şifre hiçbir yere yazılmaz ve loglanmaz. Servise ulaşılamazsa "şifre yanlış" denmez, ayrı bir hata fırlatılır.
/// </summary>
public sealed class HttpObisAuthenticator(HttpClient http) : IObisAuthenticator
{
    public async Task<bool> VerifyAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        HttpResponseMessage response;
        try
        {
            response = await http.PostAsJsonAsync("api/auth/verify", new VerifyRequest(email, password), cancellationToken);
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
            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                throw new ObisAuthenticationUnavailableException("OBİS servisi isteği reddetti: servis anahtarı (Obis:Http:ApiKey) eksik veya hatalı.");
            }
            if (!response.IsSuccessStatusCode)
            {
                throw new ObisAuthenticationUnavailableException($"OBİS kimlik doğrulama servisi hata döndürdü: HTTP {(int)response.StatusCode}.");
            }
            try
            {
                var body = await response.Content.ReadFromJsonAsync<VerifyResponse>(cancellationToken);
                return body?.Valid ?? throw new ObisAuthenticationUnavailableException("OBİS kimlik doğrulama servisi boş yanıt döndürdü.");
            }
            catch (JsonException ex)
            {
                throw new ObisAuthenticationUnavailableException("OBİS kimlik doğrulama yanıtı okunamadı.", ex);
            }
        }
    }

    private sealed record VerifyRequest(string Email, string Password);

    private sealed record VerifyResponse(bool? Valid);
}
