using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OgrenciDanismanlik.Application.Curricula;
using OgrenciDanismanlik.Domain;

namespace OgrenciDanismanlik.Api.Controllers;

/// <summary>
/// Bölüm müfredatı (yalnızca bölüm yetkilisi) ve öğrencinin müfredata göre eksik zorunlu dersleri (danışman ve öğrenci).
/// Not: sınıf ve metot üzerindeki [Authorize] nitelikleri VE ile birleştiği için roller her metotta ayrı yazılır.
/// </summary>
public class CurriculumController(ICurriculumService curriculum, IStudentCurriculumService studentCurriculum) : ApiControllerBase
{
    /// <summary>Bölümün müfredatı (henüz girilmediyse Exists=false).</summary>
    [HttpGet("api/curriculum")]
    [Authorize(Roles = Roles.DepartmentAdmin)]
    public async Task<ActionResult<CurriculumDetail>> Get(CancellationToken cancellationToken) =>
        FromResult(await curriculum.GetAsync(cancellationToken));

    /// <summary>Müfredat adı ve mezuniyet AKTS'si (yoksa müfredatı oluşturur).</summary>
    [HttpPut("api/curriculum")]
    [Authorize(Roles = Roles.DepartmentAdmin)]
    public async Task<ActionResult<CurriculumDetail>> Save(CurriculumRequest request, CancellationToken cancellationToken) =>
        FromResult(await curriculum.SaveAsync(request, cancellationToken));

    /// <summary>Müfredata OBİS kataloğundan ders ekler.</summary>
    [HttpPost("api/curriculum/courses")]
    [Authorize(Roles = Roles.DepartmentAdmin)]
    [ProducesResponseType(StatusCodes.Status201Created)]
    public async Task<ActionResult<CurriculumCourseItem>> AddCourse(CurriculumCourseRequest request, CancellationToken cancellationToken) =>
        FromCreatedResult(await curriculum.AddCourseAsync(request, cancellationToken), item => $"/api/curriculum/courses/{item.Id}");

    /// <summary>Müfredat dersinin yarıyılını ve zorunlu/seçmeli bilgisini değiştirir.</summary>
    [HttpPut("api/curriculum/courses/{id:int}")]
    [Authorize(Roles = Roles.DepartmentAdmin)]
    public async Task<ActionResult<CurriculumCourseItem>> UpdateCourse(int id, CurriculumCourseUpdateRequest request, CancellationToken cancellationToken) =>
        FromResult(await curriculum.UpdateCourseAsync(id, request, cancellationToken));

    /// <summary>Dersi müfredattan kaldırır.</summary>
    [HttpDelete("api/curriculum/courses/{id:int}")]
    [Authorize(Roles = Roles.DepartmentAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<ActionResult> RemoveCourse(int id, CancellationToken cancellationToken) =>
        FromNoContentResult(await curriculum.RemoveCourseAsync(id, cancellationToken));

    /// <summary>OBİS ders kataloğunda arama (en fazla 20 sonuç).</summary>
    [HttpGet("api/courses")]
    [Authorize(Roles = Roles.DepartmentAdmin)]
    public async Task<ActionResult<IReadOnlyList<CourseSearchItem>>> SearchCourses([FromQuery] string? search, CancellationToken cancellationToken) =>
        FromResult(await curriculum.SearchCoursesAsync(search, cancellationToken));

    /// <summary>Öğrencinin müfredata göre eksik zorunlu dersleri (aktif danışman ve öğrencinin kendisi).</summary>
    [HttpGet("api/students/{studentId:int}/curriculum-progress")]
    [Authorize(Roles = $"{Roles.Advisor},{Roles.Student}")]
    public async Task<ActionResult<CurriculumProgress>> Progress(int studentId, CancellationToken cancellationToken) =>
        FromResult(await studentCurriculum.GetProgressAsync(studentId, cancellationToken));
}
