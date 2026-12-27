using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using OgrenciDanismanlik.Api.Auth;
using OgrenciDanismanlik.Application.Auth;

namespace OgrenciDanismanlik.Api.Controllers;

/// <summary>
/// Giriş ve oturum. Web istemcisi ("X-Auth-Client: web") refresh token'ı httpOnly cookie'de alır/gönderir;
/// tarayıcı dışı istemci (ör. kabul betiği) yanıt gövdesinde alır ve istek gövdesinde gönderir.
/// </summary>
[Route("api/auth")]
public class AuthController(IAuthService authService) : ApiControllerBase
{
    /// <summary>
    /// Kurumsal e-posta (personel ad.soyad@selcuk.edu.tr, öğrenci ogrencino@ogr.selcuk.edu.tr) ve şifreyle giriş.
    /// Şifre OBİS'te doğrulanır, uygulamada saklanmaz. OBİS'e ulaşılamazsa 503.
    /// </summary>
    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest request, CancellationToken cancellationToken) =>
        FromAuthResult(await authService.LoginAsync(request, cancellationToken), request.RememberMe);

    /// <summary>Refresh token ile yeni token çifti alır; gönderilen refresh token geçersiz olur.</summary>
    [HttpPost("refresh")]
    [AllowAnonymous]
    public async Task<ActionResult<AuthResponse>> Refresh(
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] RefreshRequest? request, CancellationToken cancellationToken)
    {
        var refreshToken = ResolveRefreshToken(request);
        if (refreshToken is null)
        {
            return FromResult(AuthResult<AuthResponse>.Fail(AuthError.InvalidRefreshToken, "Oturum bulunamadı. Lütfen giriş yapın."));
        }

        var result = await authService.RefreshAsync(refreshToken, cancellationToken);
        if (!result.Succeeded && WebAuthCookies.IsWebClient(Request))
        {
            WebAuthCookies.Clear(Response);
        }
        return FromAuthResult(result);
    }

    [HttpPost("logout")]
    [AllowDuringAccountSetup]
    public async Task<IActionResult> Logout(
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] RefreshRequest? request, CancellationToken cancellationToken)
    {
        var refreshToken = ResolveRefreshToken(request);
        if (refreshToken is not null)
        {
            await authService.LogoutAsync(CurrentUserId, refreshToken, cancellationToken);
        }
        if (WebAuthCookies.IsWebClient(Request))
        {
            WebAuthCookies.Clear(Response);
        }
        return NoContent();
    }

    [HttpGet("me")]
    [AllowDuringAccountSetup]
    public async Task<ActionResult<UserInfo>> Me(CancellationToken cancellationToken) =>
        FromResult(await authService.GetUserAsync(CurrentUserId, cancellationToken));

    /// <summary>
    /// Birden çok rolü olan kullanıcı (bölüm başkanı: danışman + bölüm başkanı) oturumun aktif rolünü değiştirir.
    /// Mevcut refresh token iptal edilir, seçilen rolle yeni token çifti döner. Yalnızca kullanıcının sahip olduğu rollere geçilebilir.
    /// </summary>
    [HttpPost("switch-role")]
    public async Task<ActionResult<AuthResponse>> SwitchRole(SwitchRoleRequest request, CancellationToken cancellationToken)
    {
        var refreshToken = ResolveRefreshToken(new RefreshRequest(request.RefreshToken));
        if (refreshToken is null)
        {
            return FromResult(AuthResult<AuthResponse>.Fail(AuthError.InvalidRefreshToken, "Oturum bulunamadı. Lütfen giriş yapın."));
        }
        return FromAuthResult(await authService.SwitchRoleAsync(CurrentUserId, refreshToken, request.Role, cancellationToken));
    }

    /// <summary>Web: token cookie'den; diğer istemciler: istek gövdesinden.</summary>
    private string? ResolveRefreshToken(RefreshRequest? request) =>
        WebAuthCookies.IsWebClient(Request) ? WebAuthCookies.ReadRefreshToken(Request) : request?.RefreshToken;
}
