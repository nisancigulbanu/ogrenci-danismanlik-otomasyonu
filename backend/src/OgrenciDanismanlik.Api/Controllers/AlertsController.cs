using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OgrenciDanismanlik.Application.Alerts;
using OgrenciDanismanlik.Domain;

namespace OgrenciDanismanlik.Api.Controllers;

/// <summary>
/// Uyarılar (rapor F7, Senaryo 6). Asıl kurallar AlertService'tedir; GANO eşiği bölüm ayarlarındadır (DepartmentSettingsController).
/// </summary>
public class AlertsController(IAlertService alerts) : ApiControllerBase
{
    /// <summary>Öğrencinin kapanmamış uyarıları ve elle takip bilgisi (aktif danışman; bölüm yetkilisi salt okunur).</summary>
    [HttpGet("api/students/{studentId:int}/alerts")]
    [Authorize(Roles = $"{Roles.Advisor},{Roles.DepartmentAdmin}")]
    public async Task<ActionResult<StudentAlerts>> StudentAlerts(int studentId, CancellationToken cancellationToken) =>
        FromResult(await alerts.GetStudentAlertsAsync(studentId, cancellationToken));
}
