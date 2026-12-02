using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OgrenciDanismanlik.Application.AdvisorAssignments;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Domain;

namespace OgrenciDanismanlik.Api.Controllers;

/// <summary>
/// Danışman atamaları, salt okunur (6.2): atamalar yalnızca OBİS'ten gelir, bu uygulamadan yapılamaz ya da değiştirilemez
/// (rapordaki F11 / Senaryo 5'ten bilinçli sapma, hocanın kararı). Bölüm yetkilisi yalnızca kendi bölümünü görür.
/// Not: sınıf ve metot üzerindeki [Authorize] nitelikleri VE ile birleştiği için roller her metotta ayrı yazılır.
/// </summary>
public class AdvisorAssignmentsController(IAdvisorAssignmentService assignments) : ApiControllerBase
{
    /// <summary>Atamalar ekranı öğrenci listesi: aktif danışman ve atamanın başlangıcı.</summary>
    [HttpGet("api/advisor-assignments/students")]
    [Authorize(Roles = Roles.DepartmentAdmin)]
    public async Task<ActionResult<AssignmentStudentList>> Students(
        [FromQuery] AssignmentStudentQuery query, CancellationToken cancellationToken) =>
        FromResult(await assignments.ListStudentsAsync(query, cancellationToken));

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
