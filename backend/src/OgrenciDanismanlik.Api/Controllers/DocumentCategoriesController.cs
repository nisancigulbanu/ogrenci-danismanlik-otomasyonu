using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OgrenciDanismanlik.Application.Documents;
using OgrenciDanismanlik.Domain;

namespace OgrenciDanismanlik.Api.Controllers;

/// <summary>
/// Danışmanın açtığı belge kategorileri (8.6). Danışman kendi kategorilerini yönetir; öğrenci kendisine açık olanları
/// görür. Sahiplik ve öğrenci seçimi kuralları DocumentCategoryService'tedir.
/// </summary>
public class DocumentCategoriesController(IDocumentCategoryService categories) : ApiControllerBase
{
    /// <summary>Danışmanın kategorileri: açık olanlar önce; kaç öğrencinin yüklediği ve bekleyen belge sayısıyla.</summary>
    [HttpGet("api/document-categories")]
    [Authorize(Roles = Roles.Advisor)]
    public async Task<ActionResult<IReadOnlyList<DocumentCategoryItem>>> List(
        [FromQuery] bool includeArchived = false, CancellationToken cancellationToken = default) =>
        FromResult(await categories.ListMineAsync(includeArchived, cancellationToken));

    /// <summary>Kategori formundaki öğrenci seçimi: danışmanın aktif öğrencileri.</summary>
    [HttpGet("api/document-categories/student-options")]
    [Authorize(Roles = Roles.Advisor)]
    public async Task<ActionResult<IReadOnlyList<CategoryStudentOption>>> StudentOptions(CancellationToken cancellationToken) =>
        FromResult(await categories.StudentOptionsAsync(cancellationToken));

    /// <summary>Kategori ayrıntısı: seçilen öğrenciler ve her birinin durumu (yüklemedi / bekliyor / incelendi / düzeltme).</summary>
    [HttpGet("api/document-categories/{id:int}")]
    [Authorize(Roles = Roles.Advisor)]
    public async Task<ActionResult<DocumentCategoryDetail>> Get(int id, CancellationToken cancellationToken) =>
        FromResult(await categories.GetAsync(id, cancellationToken));

    /// <summary>Kategori açar; seçilen öğrencilere sistem içi bildirim gider.</summary>
    [HttpPost("api/document-categories")]
    [Authorize(Roles = Roles.Advisor)]
    [ProducesResponseType<DocumentCategoryDetail>(StatusCodes.Status201Created)]
    public async Task<ActionResult<DocumentCategoryDetail>> Create(DocumentCategoryRequest request, CancellationToken cancellationToken) =>
        FromCreatedResult(await categories.CreateAsync(request, cancellationToken), d => $"/api/document-categories/{d.Category.Id}");

    /// <summary>Kategoriyi düzenler (ad, açıklama, tarihler, öğrenciler); yeni eklenen öğrencilere bildirim gider.</summary>
    [HttpPut("api/document-categories/{id:int}")]
    [Authorize(Roles = Roles.Advisor)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<DocumentCategoryDetail>> Update(
        int id, DocumentCategoryRequest request, CancellationToken cancellationToken) =>
        FromResult(await categories.UpdateAsync(id, request, cancellationToken));

    /// <summary>Kategoriyi son günden önce kapatır; yeni yükleme alınmaz (düzeltilmiş sürüm alınır).</summary>
    [HttpPost("api/document-categories/{id:int}/close")]
    [Authorize(Roles = Roles.Advisor)]
    public async Task<ActionResult<DocumentCategoryDetail>> Close(int id, CancellationToken cancellationToken) =>
        FromResult(await categories.CloseAsync(id, cancellationToken));

    /// <summary>Kapanmış kategoriyi ana listeden arşive kaldırır; yüklenen belgeler korunur.</summary>
    [HttpPost("api/document-categories/{id:int}/archive")]
    [Authorize(Roles = Roles.Advisor)]
    public async Task<ActionResult<DocumentCategoryDetail>> Archive(int id, CancellationToken cancellationToken) =>
        FromResult(await categories.ArchiveAsync(id, cancellationToken));

    /// <summary>Belgesi olmayan kategoriyi siler; belgesi olan kategori yalnızca kapatılır (409).</summary>
    [HttpDelete("api/document-categories/{id:int}")]
    [Authorize(Roles = Roles.Advisor)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult> Delete(int id, CancellationToken cancellationToken) =>
        FromNoContentResult(await categories.DeleteAsync(id, cancellationToken));

    /// <summary>Öğrenci: aktif danışmanının ona açtığı, açık ya da yakında açılacak kategoriler ve kendi durumu.</summary>
    [HttpGet("api/student/document-categories")]
    [Authorize(Roles = Roles.Student)]
    public async Task<ActionResult<IReadOnlyList<StudentDocumentCategory>>> ListForStudent(CancellationToken cancellationToken) =>
        FromResult(await categories.ListForStudentAsync(cancellationToken));
}
