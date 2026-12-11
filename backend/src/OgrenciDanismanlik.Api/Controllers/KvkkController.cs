using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OgrenciDanismanlik.Api.Auth;
using OgrenciDanismanlik.Application.Auth;

namespace OgrenciDanismanlik.Api.Controllers;

[Route("api/kvkk")]
public class KvkkController(IKvkkNoticeProvider noticeProvider, IAuthService authService, IKvkkConsentService consentService)
    : ApiControllerBase
{
    /// <summary>
    /// KVKK aydınlatma metni. Giriş yapmadan da okunabilir; onay bekleyen kullanıcı da okuyabilmeli
    /// (hesap kapısı bu endpoint'i engellerse kullanıcı onaylayacağı metni göremez).
    /// </summary>
    [HttpGet("notice")]
    [AllowAnonymous]
    [AllowDuringAccountSetup]
    public ActionResult<KvkkNotice> Notice() => Ok(noticeProvider.GetNotice());

    /// <summary>Tüm KVKK metinleri (aydınlatma, açık rıza, gizlilik taahhüdü, çerez) ve onay maddeleri; giriş gerekmez.</summary>
    [HttpGet("documents")]
    [AllowAnonymous]
    [AllowDuringAccountSetup]
    public ActionResult<KvkkDocuments> Documents() => Ok(noticeProvider.GetDocuments());

    /// <summary>Metinlerin güncel sürümünü onaylar: rolün tüm maddeleri gönderilmelidir. Yeni token çifti döner.</summary>
    [HttpPost("consent")]
    [AllowDuringAccountSetup]
    public async Task<ActionResult<AuthResponse>> Consent(KvkkConsentRequest request, CancellationToken cancellationToken) =>
        FromAuthResult(await authService.AcceptKvkkNoticeAsync(CurrentUserId, request, cancellationToken));

    /// <summary>Kendi onay durumum ve geçmişim.</summary>
    [HttpGet("me")]
    public async Task<ActionResult<MyConsent>> Mine(CancellationToken cancellationToken) =>
        FromResult(await consentService.GetMineAsync(cancellationToken));

    /// <summary>Onam formu / gizlilik taahhüdü (PDF).</summary>
    [HttpGet("me/pdf")]
    [Produces("application/pdf")]
    public async Task<IActionResult> MinePdf(CancellationToken cancellationToken)
    {
        var result = await consentService.DownloadMineAsync(cancellationToken);
        return result.Succeeded
            ? File(result.Value!.Content, "application/pdf", result.Value.FileName)
            : ServiceProblem(result);
    }

    /// <summary>Öğrenci açık rızasını geri alır: bilgi formu, burs bilgileri ve fotoğraf silinir, oturumlar kapanır.</summary>
    [HttpPost("me/withdraw")]
    public async Task<IActionResult> Withdraw(WithdrawConsentRequest request, CancellationToken cancellationToken)
    {
        var result = await consentService.WithdrawMineAsync(request, cancellationToken);
        if (!result.Succeeded)
        {
            return ServiceProblem(result);
        }
        WebAuthCookies.Clear(Response);
        return NoContent();
    }
}
