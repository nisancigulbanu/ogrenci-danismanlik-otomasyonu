using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OgrenciDanismanlik.Application.Alerts;
using OgrenciDanismanlik.Domain;

namespace OgrenciDanismanlik.Api.Controllers;

/// <summary>
/// Uyarılar (rapor F7, Senaryo 6) ve bölüm uyarı eşikleri. Asıl kurallar AlertService'tedir.
/// Not: sınıf ve metot üzerindeki [Authorize] nitelikleri VE ile birleştiği için roller her metotta ayrı yazılır.
/// </summary>
public class AlertsController(IAlertService alerts) : ApiControllerBase
{
    /// <summary>Öğrencinin kapanmamış uyarıları ve elle takip bilgisi (aktif danışman; bölüm yetkilisi salt okunur).</summary>
    [HttpGet("api/students/{studentId:int}/alerts")]
    [Authorize(Roles = $"{Roles.Advisor},{Roles.DepartmentAdmin}")]
    public async Task<ActionResult<StudentAlerts>> StudentAlerts(int studentId, CancellationToken cancellationToken) =>
        FromResult(await alerts.GetStudentAlertsAsync(studentId, cancellationToken));

    /// <summary>Bölümün uyarı eşikleri (kayıt yoksa varsayılanlar).</summary>
    [HttpGet("api/settings/alerts")]
    [Authorize(Roles = Roles.DepartmentAdmin)]
    public async Task<ActionResult<AlertSettings>> GetSettings(CancellationToken cancellationToken) =>
        FromResult(await alerts.GetSettingsAsync(cancellationToken));

    /// <summary>Eşikleri kaydeder ve bölümün uyarılarını hemen yeniden değerlendirir.</summary>
    [HttpPut("api/settings/alerts")]
    [Authorize(Roles = Roles.DepartmentAdmin)]
    public async Task<ActionResult<AlertSettingsUpdateResult>> UpdateSettings(AlertSettingsRequest request, CancellationToken cancellationToken) =>
        FromResult(await alerts.UpdateSettingsAsync(request, cancellationToken));
}
