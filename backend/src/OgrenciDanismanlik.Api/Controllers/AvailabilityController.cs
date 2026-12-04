using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OgrenciDanismanlik.Application.Appointments;
using OgrenciDanismanlik.Domain;

namespace OgrenciDanismanlik.Api.Controllers;

/// <summary>Danışmanın haftalık müsaitlik saatleri (rapor F9). Kurallar AvailabilityService ve AppointmentRules'tadır.</summary>
[Authorize(Roles = Roles.Advisor)]
public class AvailabilityController(IAvailabilityService availability, IAppointmentService appointments) : ApiControllerBase
{
    /// <summary>Giriş yapmış danışmanın haftalık müsaitlik aralıkları ve dilim süresi.</summary>
    [HttpGet("api/availability/me")]
    public async Task<ActionResult<AvailabilityResponse>> GetMine(CancellationToken cancellationToken) =>
        FromResult(await availability.GetMineAsync(cancellationToken));

    /// <summary>
    /// Kaydetmeden önce: müsaitlik verilen aralıklarla değişirse dışarıda kalacak randevular. Danışmana kayıttan önce
    /// gösterilir; randevular silinmez, danışman kayıttan sonra yeni saat önerir ya da iptal eder.
    /// </summary>
    [HttpPost("api/availability/me/impact")]
    public async Task<ActionResult<AvailabilityImpact>> Impact(AvailabilityRequest request, CancellationToken cancellationToken) =>
        FromResult(await appointments.GetAvailabilityImpactAsync(request.Windows, cancellationToken));

    /// <summary>Haftalık müsaitliği bütünüyle değiştirir. Mevcut randevular etkilenmez (dışarıda kalanlar listelenir).</summary>
    [HttpPut("api/availability/me")]
    public async Task<ActionResult<AvailabilityResponse>> ReplaceMine(AvailabilityRequest request, CancellationToken cancellationToken) =>
        FromResult(await availability.ReplaceMineAsync(request, cancellationToken));
}
