using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace OgrenciDanismanlik.Api.Auth;

/// <summary>appsettings içindeki "WebAuth" bölümü.</summary>
public class WebAuthOptions
{
    public const string SectionName = "WebAuth";

    /// <summary>Web istemcisinin çalıştığı adres(ler). Cookie kullanan isteklerde Origin bu listede olmalıdır.</summary>
    public string[] AllowedOrigins { get; set; } = [];
}

/// <summary>
/// Web istemcisi için refresh token'ı httpOnly cookie'de taşır (JavaScript okuyamaz; XSS'e karşı korur).
/// Web istemcisi her istekte "X-Auth-Client: web" başlığını gönderir; başlık yoksa (tarayıcı dışı istemci) token yanıt gövdesinde döner.
/// </summary>
public class WebAuthCookies(IOptions<WebAuthOptions> options)
{
    public const string ClientHeader = "X-Auth-Client";
    public const string WebClient = "web";
    public const string RefreshCookie = "od_refresh";
    private const string PersistentCookie = "od_refresh_persist";
    private const string CookiePath = "/api/auth";

    public static bool IsWebClient(HttpRequest request) => request.Headers[ClientHeader] == WebClient;

    public bool IsOriginAllowed(HttpRequest request)
    {
        var origin = request.Headers.Origin.ToString();
        return origin.Length > 0 &&
               options.Value.AllowedOrigins.Any(o => string.Equals(o.TrimEnd('/'), origin, StringComparison.OrdinalIgnoreCase));
    }

    public static string? ReadRefreshToken(HttpRequest request) =>
        request.Cookies.TryGetValue(RefreshCookie, out var token) && token.Length > 0 ? token : null;

    /// <summary>"Beni hatırla" seçimi; yenilemede cookie aynı kalıcılıkla yeniden yazılsın diye ayrı cookie'de tutulur.</summary>
    public static bool ReadPersistent(HttpRequest request) => request.Cookies[PersistentCookie] == "1";

    /// <summary>persistent=false ise oturum cookie'si olur: tarayıcı kapanınca silinir.</summary>
    public static void Write(HttpResponse response, string refreshToken, DateTime expiresAt, bool persistent)
    {
        response.Cookies.Append(RefreshCookie, refreshToken, Options(persistent ? expiresAt : null));
        response.Cookies.Append(PersistentCookie, persistent ? "1" : "0", Options(persistent ? expiresAt : null));
    }

    public static void Clear(HttpResponse response)
    {
        response.Cookies.Delete(RefreshCookie, Options(null));
        response.Cookies.Delete(PersistentCookie, Options(null));
    }

    private static CookieOptions Options(DateTime? expires) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = CookiePath,                 // cookie yalnızca /api/auth isteklerine gider
        Expires = expires,
        IsEssential = true
    };
}

/// <summary>
/// CSRF koruması: web istemcisinden gelen (X-Auth-Client: web) ve veri değiştiren her istekte
/// Origin başlığının izinli adreslerden biri olması zorunludur. SameSite=Strict cookie ve özel başlıkla birlikte
/// üç katmanlı koruma sağlar. Origin hiç yoksa da reddedilir.
/// </summary>
public class WebOriginGuardMiddleware(RequestDelegate next, WebAuthCookies cookies)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var request = context.Request;
        var isStateChanging = !HttpMethods.IsGet(request.Method) && !HttpMethods.IsHead(request.Method) && !HttpMethods.IsOptions(request.Method);

        if (isStateChanging && WebAuthCookies.IsWebClient(request) && !cookies.IsOriginAllowed(request))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "İstek kaynağı doğrulanamadı.",
                Extensions = { ["code"] = "origin_rejected" }
            }, (System.Text.Json.JsonSerializerOptions?)null, "application/problem+json");
            return;
        }

        await next(context);
    }
}
