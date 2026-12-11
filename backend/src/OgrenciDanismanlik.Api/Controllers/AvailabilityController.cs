using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OgrenciDanismanlik.Application.Appointments;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Api.Controllers;

/// <summary>
/// Danışmanın döneme göre haftalık müsaitlik saatleri (rapor F9, 8.5). Dönem (academicYear + season) verilmezse güncel
/// dönem. Kurallar AvailabilityService, AvailabilityTermRules ve AppointmentRules'tadır.
/// </summary>
[Authorize(Roles = Roles.Advisor)]
public class AvailabilityController(IAvailabilityService availability, IAppointmentService appointments) : ApiControllerBase
{
    /// <summary>
    /// Giriş yapmış danışmanın seçilen dönemdeki haftalık müsaitlik aralıkları, dilim süresi ve seçilebilir dönemler.
    /// </summary>
    [HttpGet("api/availability/me")]
    public async Task<ActionResult<AvailabilityResponse>> GetMine(
        [FromQuery] string? academicYear, [FromQuery] TermSeason? season, CancellationToken cancellationToken) =>
        FromResult(await availability.GetMineAsync(academicYear, season, cancellationToken));

    /// <summary>
    /// Kaydetmeden önce: müsaitlik verilen aralıklarla değişirse dışarıda kalacak randevular. Danışmana kayıttan önce
    /// gösterilir; randevular silinmez, danışman kayıttan sonra yeni saat önerir ya da iptal eder.
    /// </summary>
    [HttpPost("api/availability/me/impact")]
    public async Task<ActionResult<AvailabilityImpact>> Impact(AvailabilityRequest request, CancellationToken cancellationToken) =>
        FromResult(await appointments.GetAvailabilityImpactAsync(request, cancellationToken));

    /// <summary>
    /// Bir dönemin haftalık müsaitliğini bütünüyle değiştirir (yalnızca güncel ve sonraki dönem). Diğer dönemler ve
    /// mevcut randevular etkilenmez (dışarıda kalanlar listelenir).
    /// </summary>
    [HttpPut("api/availability/me")]
    public async Task<ActionResult<AvailabilityResponse>> ReplaceMine(AvailabilityRequest request, CancellationToken cancellationToken) =>
        FromResult(await availability.ReplaceMineAsync(request, cancellationToken));
}
