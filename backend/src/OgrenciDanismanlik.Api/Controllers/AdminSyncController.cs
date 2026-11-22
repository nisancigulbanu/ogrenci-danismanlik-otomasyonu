using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Obis;
using OgrenciDanismanlik.Domain;

namespace OgrenciDanismanlik.Api.Controllers;

/// <summary>
/// Sistem yöneticisinin OBİS senkronizasyonu ekranı (rapor Bölüm 4 ve 8.6). Asıl kurallar SyncAdminService'tedir.
/// Öğrenci verisi dönmez.
/// </summary>
[Route("api/admin/sync")]
[Authorize(Roles = Roles.SystemAdmin)]
public class AdminSyncController(ISyncAdminService sync) : ApiControllerBase
{
    /// <summary>Çalışıyor mu, son başarılı güncelleme, gece görevi ve sonraki planlı çalışma.</summary>
    [HttpGet]
    public async Task<ActionResult<SyncStatus>> GetStatus(CancellationToken cancellationToken) =>
        FromResult(await sync.GetStatusAsync(cancellationToken));

    /// <summary>Çalışma geçmişi, en yenisi önce.</summary>
    [HttpGet("runs")]
    public async Task<ActionResult<PagedResult<SyncRunItem>>> GetRuns(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default) =>
        FromResult(await sync.GetRunsAsync(page, pageSize, cancellationToken));

    /// <summary>"Şimdi çalıştır": senkronizasyonu arka planda başlatır (202); zaten çalışıyorsa 409.</summary>
    [HttpPost("run")]
    [ProducesResponseType<SyncStatus>(StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SyncStatus>> Run(CancellationToken cancellationToken)
    {
        var result = await sync.TriggerAsync(cancellationToken);
        return result.Succeeded ? Accepted(result.Value) : FromResult(result);
    }
}
