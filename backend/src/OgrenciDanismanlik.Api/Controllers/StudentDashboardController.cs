using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OgrenciDanismanlik.Application.Dashboard;
using OgrenciDanismanlik.Domain;

namespace OgrenciDanismanlik.Api.Controllers;

/// <summary>Öğrenci ana sayfası (rapor Bölüm 4 ve 12). Asıl kurallar StudentDashboardService'tedir.</summary>
public class StudentDashboardController(IStudentDashboardService dashboard) : ApiControllerBase
{
    /// <summary>Danışman bilgisi, akademik özet, randevular, belge durumu ve paylaşılan son görüşme notları.</summary>
    [HttpGet("api/student/dashboard")]
    [Authorize(Roles = Roles.Student)]
    public async Task<ActionResult<StudentDashboard>> Get(CancellationToken cancellationToken) =>
        FromResult(await dashboard.GetAsync(cancellationToken));
}
