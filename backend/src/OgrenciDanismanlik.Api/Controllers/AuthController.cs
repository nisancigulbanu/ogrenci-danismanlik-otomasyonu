using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OgrenciDanismanlik.Api.Auth;
using OgrenciDanismanlik.Application.Auth;

namespace OgrenciDanismanlik.Api.Controllers;

[Route("api/auth")]
public class AuthController(IAuthService authService) : ApiControllerBase
{
    /// <summary>Kullanıcı adı (öğrenci no veya personel kullanıcı adı) ve şifreyle giriş.</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest request, CancellationToken cancellationToken) =>
        FromResult(await authService.LoginAsync(request, cancellationToken));

    /// <summary>Refresh token ile yeni token çifti alır; gönderilen refresh token geçersiz olur.</summary>
    [HttpPost("refresh")]
    [AllowAnonymous]
    public async Task<ActionResult<AuthResponse>> Refresh(RefreshRequest request, CancellationToken cancellationToken) =>
        FromResult(await authService.RefreshAsync(request.RefreshToken, cancellationToken));

    [HttpPost("logout")]
    [AllowDuringAccountSetup]
    public async Task<IActionResult> Logout(RefreshRequest request, CancellationToken cancellationToken)
    {
        await authService.LogoutAsync(CurrentUserId, request.RefreshToken, cancellationToken);
        return NoContent();
    }

    [HttpGet("me")]
    [AllowDuringAccountSetup]
    public async Task<ActionResult<UserInfo>> Me(CancellationToken cancellationToken) =>
        FromResult(await authService.GetUserAsync(CurrentUserId, cancellationToken));

    /// <summary>Şifre değiştirir; diğer oturumlar kapanır, yeni token çifti döner.</summary>
    [HttpPost("change-password")]
    [AllowDuringAccountSetup]
    public async Task<ActionResult<AuthResponse>> ChangePassword(ChangePasswordRequest request, CancellationToken cancellationToken) =>
        FromResult(await authService.ChangePasswordAsync(CurrentUserId, request, cancellationToken));
}
