using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OgrenciDanismanlik.Application.Appointments;
using OgrenciDanismanlik.Domain;

namespace OgrenciDanismanlik.Api.Controllers;

/// <summary>Danışmanın haftalık müsaitlik saatleri (rapor F9). Kurallar AvailabilityService ve AppointmentRules'tadır.</summary>
[Authorize(Roles = Roles.Advisor)]
public class AvailabilityController(IAvailabilityService availability) : ApiControllerBase
{
    /// <summary>Giriş yapmış danışmanın haftalık müsaitlik aralıkları ve dilim süresi.</summary>
    [HttpGet("api/availability/me")]
    public async Task<ActionResult<AvailabilityResponse>> GetMine(CancellationToken cancellationToken) =>
        FromResult(await availability.GetMineAsync(cancellationToken));

    /// <summary>Haftalık müsaitliği bütünüyle değiştirir. Mevcut randevular etkilenmez.</summary>
    [HttpPut("api/availability/me")]
    public async Task<ActionResult<AvailabilityResponse>> ReplaceMine(AvailabilityRequest request, CancellationToken cancellationToken) =>
        FromResult(await availability.ReplaceMineAsync(request, cancellationToken));
}
