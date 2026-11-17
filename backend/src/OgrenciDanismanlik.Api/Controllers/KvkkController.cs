using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OgrenciDanismanlik.Api.Auth;
using OgrenciDanismanlik.Application.Auth;

namespace OgrenciDanismanlik.Api.Controllers;

[Route("api/kvkk")]
public class KvkkController(IKvkkNoticeProvider noticeProvider, IAuthService authService) : ApiControllerBase
{
    /// <summary>
    /// KVKK aydınlatma metni. Giriş yapmadan da okunabilir; onay bekleyen kullanıcı da okuyabilmeli
    /// (hesap kapısı bu endpoint'i engellerse kullanıcı onaylayacağı metni göremez).
    /// </summary>
    [HttpGet("notice")]
    [AllowAnonymous]
    [AllowDuringAccountSetup]
    public ActionResult<KvkkNotice> Notice() => Ok(noticeProvider.GetNotice());

    /// <summary>Aydınlatma metninin güncel sürümünü onaylar; yeni token çifti döner.</summary>
    [HttpPost("consent")]
    [AllowDuringAccountSetup(AllowWhilePasswordChangeRequired = false)]   // sıra: önce şifre, sonra KVKK
    public async Task<ActionResult<AuthResponse>> Consent(CancellationToken cancellationToken) =>
        FromAuthResult(await authService.AcceptKvkkNoticeAsync(CurrentUserId, cancellationToken));
}
