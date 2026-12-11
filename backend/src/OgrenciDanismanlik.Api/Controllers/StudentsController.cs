using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Students;
using OgrenciDanismanlik.Application.Students.Filters;
using OgrenciDanismanlik.Domain;

namespace OgrenciDanismanlik.Api.Controllers;

/// <summary>Öğrenci bilgileri (OBİS'ten gelen, salt okunur). Kim neyi görebilir: IStudentAccessPolicy.</summary>
[Route("api/students")]
[Authorize(Roles = $"{Roles.Student},{Roles.Advisor},{Roles.DepartmentAdmin}")]
public class StudentsController(IStudentQueryService students, IStudentListExcelWriter excel, IAppClock clock) : ApiControllerBase
{
    /// <summary>
    /// Filtrelenmiş listeyi Excel'e aktarır (5.8): listeyle aynı filtre parametreleri ve aynı sıra, sayfalama yok.
    /// Yalnızca danışman (kendi öğrencileri) ve bölüm yetkilisi (bölümü). Dışa aktarma kayda geçer.
    /// </summary>
    [HttpGet("export")]
    [Authorize(Roles = $"{Roles.Advisor},{Roles.DepartmentAdmin}")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")]
    public async Task<ActionResult> Export([FromQuery] StudentListQuery query, [FromQuery(Name = "c")] string[]? c,
        CancellationToken cancellationToken)
    {
        query.SetConditions(c);
        var result = await students.ExportAsync(query, cancellationToken);
        if (!result.Succeeded)
        {
            return FromResult(result).Result!;
        }
        var now = clock.LocalNow;
        var bytes = excel.Write(result.Value!, now);
        Response.Headers.CacheControl = "private, no-store";
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"ogrenciler-{now:yyyy-MM-dd-HHmm}.xlsx");
    }

    /// <summary>
    /// Arama, filtre ve sayfalama destekli öğrenci listesi. c: özel filtre koşulu "alan:işlem:değer" (8.3), birden çok
    /// kez verilebilir, hepsi sağlanmalı; alanlar GET api/students/filter-fields'tan (yalnızca danışman ve bölüm yetkilisi).
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<StudentListItem>>> List([FromQuery] StudentListQuery query,
        [FromQuery(Name = "c")] string[]? c, CancellationToken cancellationToken)
    {
        query.SetConditions(c);
        return FromResult(await students.ListAsync(query, cancellationToken));
    }

    /// <summary>Özel filtrenin alan kataloğu (8.3): alanlar, gruplar, işlemler, seçenekler ve sınırlar.</summary>
    [HttpGet("filter-fields")]
    [Authorize(Roles = $"{Roles.Advisor},{Roles.DepartmentAdmin}")]
    public ActionResult<StudentFilterCatalogResponse> FilterFields() => StudentFilterCatalog.Catalog;

    /// <summary>Öğrenci detayı: kimlik, GANO, dönem ortalamaları, AKTS, danışman. Ders ve not listesi kapsam dışıdır (5.9).</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<StudentDetail>> Detail(int id, CancellationToken cancellationToken) =>
        FromResult(await students.GetDetailAsync(id, cancellationToken));
}
