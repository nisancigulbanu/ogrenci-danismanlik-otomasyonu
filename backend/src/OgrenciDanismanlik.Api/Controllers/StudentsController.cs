using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Students;
using OgrenciDanismanlik.Domain;

namespace OgrenciDanismanlik.Api.Controllers;

/// <summary>Öğrenci bilgileri (OBİS'ten gelen, salt okunur). Kim neyi görebilir: IStudentAccessPolicy.</summary>
[Route("api/students")]
[Authorize(Roles = $"{Roles.Student},{Roles.Advisor},{Roles.DepartmentAdmin}")]
public class StudentsController(IStudentQueryService students) : ApiControllerBase
{
    /// <summary>Arama, filtre ve sayfalama destekli öğrenci listesi.</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<StudentListItem>>> List([FromQuery] StudentListQuery query, CancellationToken cancellationToken) =>
        FromResult(await students.ListAsync(query, cancellationToken));

    /// <summary>Öğrenci detayı: kimlik, GANO, dönem ortalamaları, bu dönemki dersler, devamsızlık, danışman.</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<StudentDetail>> Detail(int id, CancellationToken cancellationToken) =>
        FromResult(await students.GetDetailAsync(id, cancellationToken));

    /// <summary>Tüm dönemlerin dersleri ve harf notları.</summary>
    [HttpGet("{id:int}/transcript")]
    public async Task<ActionResult<Transcript>> Transcript(int id, CancellationToken cancellationToken) =>
        FromResult(await students.GetTranscriptAsync(id, cancellationToken));
}
