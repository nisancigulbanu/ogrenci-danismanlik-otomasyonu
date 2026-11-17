using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OgrenciDanismanlik.Api.Auth;
using OgrenciDanismanlik.Application.Auth;

namespace OgrenciDanismanlik.Api.Controllers;

[Route("api/kvkk")]
public class KvkkController(IKvkkNoticeProvider noticeProvider, IAuthService authService) : ApiControllerBase
{
    /// <summary>KVKK aydınlatma metni (giriş yapmadan da okunabilir).</summary>
    [HttpGet("notice")]
    [AllowAnonymous]
    public ActionResult<KvkkNotice> Notice() => Ok(noticeProvider.GetNotice());

    /// <summary>Aydınlatma metninin güncel sürümünü onaylar; yeni token çifti döner.</summary>
    [HttpPost("consent")]
    [AllowDuringAccountSetup]
    public async Task<ActionResult<AuthResponse>> Consent(CancellationToken cancellationToken) =>
        FromResult(await authService.AcceptKvkkNoticeAsync(CurrentUserId, cancellationToken));
}
