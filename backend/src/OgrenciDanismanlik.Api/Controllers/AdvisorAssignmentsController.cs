using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OgrenciDanismanlik.Application.AdvisorAssignments;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Domain;

namespace OgrenciDanismanlik.Api.Controllers;

/// <summary>
/// Danışman atama (rapor F11, Senaryo 5): yalnızca bölüm yetkilisi, yalnızca kendi bölümü.
/// Asıl kurallar (bölüm sınırı, tek aktif atama, hepsi-ya-da-hiçbiri) AdvisorAssignmentService'tedir.
/// Not: sınıf ve metot üzerindeki [Authorize] nitelikleri VE ile birleştiği için roller her metotta ayrı yazılır.
/// </summary>
public class AdvisorAssignmentsController(IAdvisorAssignmentService assignments) : ApiControllerBase
{
    /// <summary>Atama ekranı öğrenci listesi: aktif danışman, kaynak (OBS/elle) ve OBİS ile uyuşmazlık bilgisi.</summary>
    [HttpGet("api/advisor-assignments/students")]
    [Authorize(Roles = Roles.DepartmentAdmin)]
    public async Task<ActionResult<AssignmentStudentList>> Students(
        [FromQuery] AssignmentStudentQuery query, CancellationToken cancellationToken) =>
        FromResult(await assignments.ListStudentsAsync(query, cancellationToken));

    /// <summary>
    /// Seçilen öğrencileri bir danışmana atar (tek öğrenci için de aynı endpoint). Mevcut atamalar kapatılır,
    /// yenileri açılır. Bir öğrenci bile geçersizse hiçbir atama yapılmaz.
    /// </summary>
    [HttpPost("api/advisor-assignments")]
    [Authorize(Roles = Roles.DepartmentAdmin)]
    [ProducesResponseType<AssignAdvisorResult>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AssignAdvisorResult>> Assign(AssignAdvisorRequest request, CancellationToken cancellationToken) =>
        FromResult(await assignments.AssignAsync(request, cancellationToken));

    /// <summary>
    /// Öğrencinin danışman atama geçmişi (aktif atama önce, sonra en yeniden eskiye). Bölüm yetkilisi (kendi bölümü) ve
    /// öğrencinin aktif danışmanı görebilir.
    /// </summary>
    [HttpGet("api/students/{studentId:int}/advisor-assignments")]
    [Authorize(Roles = $"{Roles.DepartmentAdmin},{Roles.Advisor}")]
    public async Task<ActionResult<AssignmentHistory>> History(int studentId, CancellationToken cancellationToken) =>
        FromResult(await assignments.GetHistoryAsync(studentId, cancellationToken));

    /// <summary>Bölümün danışmanları ve her birinin aktif öğrenci sayısı.</summary>
    [HttpGet("api/advisors")]
    [Authorize(Roles = Roles.DepartmentAdmin)]
    public async Task<ActionResult<PagedResult<AdvisorListItem>>> Advisors(
        [FromQuery] AdvisorListQuery query, CancellationToken cancellationToken) =>
        FromResult(await assignments.ListAdvisorsAsync(query, cancellationToken));
}
