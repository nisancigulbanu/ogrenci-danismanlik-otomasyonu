using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OgrenciDanismanlik.Application.Dashboard;
using OgrenciDanismanlik.Domain;

namespace OgrenciDanismanlik.Api.Controllers;

/// <summary>Danışman paneli (rapor Senaryo 1). Asıl kurallar AdvisorDashboardService'tedir.</summary>
public class AdvisorDashboardController(IAdvisorDashboardService dashboard) : ApiControllerBase
{
    /// <summary>Panel özeti: öğrenci sayısı, dikkat gerektiren öğrenciler, takipler ve planlanan görüşmeler.</summary>
    [HttpGet("api/advisor/dashboard")]
    [Authorize(Roles = Roles.Advisor)]
    public async Task<ActionResult<AdvisorDashboard>> Get(CancellationToken cancellationToken) =>
        FromResult(await dashboard.GetAsync(cancellationToken));
}
