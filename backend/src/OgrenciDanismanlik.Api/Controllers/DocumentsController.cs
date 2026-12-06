using System.Net.Mime;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Documents;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Api.Controllers;

/// <summary>Belge yükleme formu (multipart/form-data).</summary>
public sealed class DocumentUploadForm
{
    public IFormFile? File { get; set; }
    /// <summary>Kategori seçilmediyse yalnızca "Other" (Diğer) kabul edilir.</summary>
    public DocumentType Type { get; set; } = DocumentType.Other;

    /// <summary>Danışmanın açtığı kategoriye yükleniyorsa kategorinin Id'si (8.6).</summary>
    public int? CategoryId { get; set; }

    public string? Description { get; set; }

    /// <summary>"Düzeltme istendi" denen belgenin yerine gönderiliyorsa o belgenin Id'si.</summary>
    public int? ReplacesDocumentId { get; set; }
}

/// <summary>
/// Öğrenci belgeleri (rapor F10, Senaryo 4). Rol kontrolü burada kaba olarak yapılır; asıl kurallar
/// (sahiplik, aktif danışman, dosya imzası ve boyutu, durum geçişleri) DocumentService ve DocumentRules'tadır.
/// Not: sınıf ve metot üzerindeki [Authorize] nitelikleri VE ile birleştiği için roller her metotta ayrı yazılır.
/// </summary>
public class DocumentsController(IDocumentService documents) : ApiControllerBase
{
    private const string StudentOrAdvisor = $"{Roles.Student},{Roles.Advisor}";

    /// <summary>
    /// Belgeler: öğrenci kendisininkileri, danışman aktif öğrencilerininkileri görür. studentId danışman ve bölüm yetkilisi
    /// içindir; bölüm yetkilisi yalnızca studentId ile, kendi bölümündeki öğrenci için salt okunur görür.
    /// scope: Current (bu dönem + işi bitmemişler), Archive (geçmiş dönemler; academicYear + season ile tek dönem), All.
    /// categoryId / type ile süzülür.
    /// </summary>
    [HttpGet("api/documents")]
    [Authorize(Roles = $"{StudentOrAdvisor},{Roles.DepartmentAdmin}")]
    public async Task<ActionResult<DocumentList>> List(
        CancellationToken cancellationToken,
        [FromQuery] DocumentView view = DocumentView.All,
        [FromQuery] int? studentId = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] DocumentScope scope = DocumentScope.All,
        [FromQuery] int? categoryId = null,
        [FromQuery] DocumentType? type = null,
        [FromQuery] string? academicYear = null,
        [FromQuery] TermSeason? season = null) =>
        FromResult(await documents.ListAsync(view, studentId, page, pageSize,
            new DocumentListFilter(scope, categoryId, type, academicYear, season), cancellationToken));

    /// <summary>Arşivde belgesi olan geçmiş dönemler (yeniden eskiye); arşiv sekmesinin dönem seçicisi için.</summary>
    [HttpGet("api/documents/archive-terms")]
    [Authorize(Roles = $"{StudentOrAdvisor},{Roles.DepartmentAdmin}")]
    public async Task<ActionResult<IReadOnlyList<DocumentArchiveTerm>>> ArchiveTerms(
        CancellationToken cancellationToken, [FromQuery] int? studentId = null) =>
        FromResult(await documents.ArchiveTermsAsync(studentId, cancellationToken));

    /// <summary>Belge yükler (PDF/JPG/PNG, en fazla 10 MB; tür dosyanın içeriğinden denetlenir).</summary>
    [HttpPost("api/documents")]
    [Authorize(Roles = Roles.Student)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(DocumentRules.MaxFileBytes + 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = DocumentRules.MaxFileBytes + 1024 * 1024)]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<DocumentItem>> Upload([FromForm] DocumentUploadForm form, CancellationToken cancellationToken)
    {
        if (form.File is null)
        {
            return FromResult(ServiceResult<DocumentItem>.Fail(ServiceError.Validation, "Yüklenecek dosyayı seçin."));
        }
        await using var content = form.File.OpenReadStream();
        var result = await documents.UploadAsync(
            new DocumentUploadRequest(form.Type, form.Description, form.ReplacesDocumentId, form.CategoryId),
            new DocumentUpload(form.File.FileName, form.File.Length, content),
            cancellationToken);
        return FromCreatedResult(result, d => $"/api/documents/{d.Id}/file");
    }

    /// <summary>
    /// Belgenin dosyası. inline=true tarayıcıda görüntülemek, aksi halde indirmek içindir. İndirme audit log'a yazılır.
    /// Bölüm yetkilisi kendi bölümündeki öğrencinin belgesini görüntüleyebilir.
    /// </summary>
    [HttpGet("api/documents/{id:int}/file")]
    [Authorize(Roles = $"{StudentOrAdvisor},{Roles.DepartmentAdmin}")]
    [ProducesResponseType<FileStreamResult>(StatusCodes.Status200OK, "application/octet-stream")]
    public async Task<ActionResult> Download(int id, CancellationToken cancellationToken, [FromQuery] bool inline = false)
    {
        var result = await documents.OpenFileAsync(id, cancellationToken);
        if (!result.Succeeded)
        {
            return FromResult(result).Result!;
        }
        var file = result.Value!;
        // Tarayıcı içerik türünü tahmin etmesin; tür sunucuda dosya imzasından belirlendi
        Response.Headers[HeaderNames.XContentTypeOptions] = "nosniff";
        var disposition = new ContentDisposition { Inline = inline, FileName = AsciiFallback(file.FileName) };
        Response.Headers[HeaderNames.ContentDisposition] =
            $"{disposition}; filename*=UTF-8''{Uri.EscapeDataString(file.FileName)}";
        return File(file.Content, file.ContentType);
    }

    /// <summary>Danışman belgeyi inceler: incelendi veya (notla) düzeltme istendi.</summary>
    [HttpPost("api/documents/{id:int}/review")]
    [Authorize(Roles = Roles.Advisor)]
    [ProducesResponseType<DocumentItem>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<DocumentItem>> Review(int id, ReviewDocumentRequest request, CancellationToken cancellationToken) =>
        FromResult(await documents.ReviewAsync(id, request, cancellationToken));

    /// <summary>Öğrenci henüz incelenmemiş belgesini geri çeker; dosya diskten de silinir.</summary>
    [HttpDelete("api/documents/{id:int}")]
    [Authorize(Roles = Roles.Student)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult> Delete(int id, CancellationToken cancellationToken) =>
        FromNoContentResult(await documents.DeleteAsync(id, cancellationToken));

    /// <summary>Eski tarayıcılar için ASCII ad (Türkçe karakterler "_" olur); asıl ad filename* ile UTF-8 verilir.</summary>
    private static string AsciiFallback(string name) =>
        new(name.Select(c => c is >= ' ' and <= '~' && c != '"' && c != '\\' ? c : '_').ToArray());
}
