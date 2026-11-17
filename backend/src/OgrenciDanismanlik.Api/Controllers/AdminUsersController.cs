using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OgrenciDanismanlik.Application.Auth;
using OgrenciDanismanlik.Domain;

namespace OgrenciDanismanlik.Api.Controllers;

[Route("api/admin/users")]
[Authorize(Roles = $"{Roles.DepartmentAdmin},{Roles.SystemAdmin}")]
public class AdminUsersController(IAuthService authService) : ApiControllerBase
{
    /// <summary>
    /// Geçici şifre üretir (yanıtta bir kez gösterilir); kullanıcı ilk girişte şifresini değiştirmek zorundadır.
    /// Bölüm yetkilisi yalnızca öğrenci/danışman hesaplarını sıfırlayabilir.
    /// </summary>
    [HttpPost("{userName}/reset-password")]
    public async Task<ActionResult<PasswordResetResponse>> ResetPassword(string userName, CancellationToken cancellationToken) =>
        FromResult(await authService.ResetPasswordAsync(CurrentUserId, userName, cancellationToken));
}
