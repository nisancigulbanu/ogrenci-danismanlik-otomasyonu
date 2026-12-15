using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OgrenciDanismanlik.Application.Archive;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Api.Controllers;

/// <summary>
/// İsteğe bağlı yıl/dönem sonu arşivleme (ZIP dışa aktarım ve kapanmış belge kategorilerinin arşive kaldırılması).
/// Hiçbir veriyi otomatik silmez; yalnızca yetkili danışman veya bölüm başkanı istediğinde çalışır.
/// </summary>
public class ArchiveController(IArchiveService archive, IStudentArchiveService studentArchive) : ApiControllerBase
{
    /// <summary>
    /// Arşivdeki öğrenciler (mezun, kaydı silinmiş, yatay geçiş, OBİS'ten kalkmış): danışman kendi eski öğrencilerini,
    /// bölüm başkanı bölümün tümünü salt okunur görür (Salı revizyonu, madde 2).
    /// </summary>
    [HttpGet("api/archive/students")]
    [Authorize(Roles = $"{Roles.Advisor},{Roles.DepartmentAdmin}")]
    public async Task<ActionResult<PagedResult<ArchivedStudentItem>>> Students([FromQuery] ArchivedStudentQuery query,
        CancellationToken cancellationToken) =>
        FromResult(await studentArchive.ListAsync(query, cancellationToken));

    /// <summary>Arşivdeki öğrencinin salt okunur kaydı: OBİS bilgileri, danışmanlık dönemleri, görüşme notları, belgeler.</summary>
    [HttpGet("api/archive/students/{id:int}")]
    [Authorize(Roles = $"{Roles.Advisor},{Roles.DepartmentAdmin}")]
    public async Task<ActionResult<ArchivedStudentDetail>> Student(int id, CancellationToken cancellationToken) =>
        FromResult(await studentArchive.GetAsync(id, cancellationToken));

    /// <summary>Arşivdeki öğrencinin belgesini indirir.</summary>
    [HttpGet("api/archive/students/{id:int}/documents/{documentId:int}/file")]
    [Authorize(Roles = $"{Roles.Advisor},{Roles.DepartmentAdmin}")]
    [ProducesResponseType<FileStreamResult>(StatusCodes.Status200OK, "application/octet-stream")]
    public async Task<ActionResult> DownloadDocument(int id, int documentId, CancellationToken cancellationToken)
    {
        var result = await studentArchive.DownloadDocumentAsync(id, documentId, cancellationToken);
        if (!result.Succeeded)
        {
            return FromResult(result).Result!;
        }
        Response.Headers.CacheControl = "private, no-store";
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(result.Value!.Content, result.Value.ContentType, result.Value.FileName);
    }

    /// <summary>Seçilebilir dönemler, aktif kayıt sayıları ve eski öğrencilere ait kendi not sayısı özeti.</summary>
    [HttpGet("api/archive/summary")]
    [Authorize(Roles = $"{Roles.Advisor},{Roles.DepartmentAdmin}")]
    public async Task<ActionResult<ArchiveSummary>> Summary(CancellationToken cancellationToken) =>
        FromResult(await archive.GetSummaryAsync(cancellationToken));

    /// <summary>Tüm öğrenci, görüşme notu, görüşme saati ve belge dosyalarını ZIP arşivi olarak indirir.</summary>
    [HttpGet("api/archive/export")]
    [Authorize(Roles = $"{Roles.Advisor},{Roles.DepartmentAdmin}")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK, "application/zip")]
    public async Task<ActionResult> Export(
        [FromQuery] string? academicYear,
        [FromQuery] TermSeason? season,
        [FromQuery] bool includeFormerStudents = true,
        CancellationToken cancellationToken = default)
    {
        var result = await archive.ExportZipAsync(academicYear, season, includeFormerStudents, cancellationToken);
        if (!result.Succeeded)
        {
            return FromResult(result).Result!;
        }
        Response.Headers.CacheControl = "private, no-store";
        return File(result.Value!.ZipBytes, "application/zip", result.Value.FileName);
    }

    /// <summary>Danışmanın kapanmış belge kategorilerini ana listeden arşive kaldırır (belgeler silinmez).</summary>
    [HttpPost("api/archive/archive-closed-categories")]
    [Authorize(Roles = Roles.Advisor)]
    public async Task<ActionResult<ArchiveCategoryResetResult>> ArchiveClosedCategories(CancellationToken cancellationToken) =>
        FromResult(await archive.ArchiveClosedCategoriesAsync(cancellationToken));
}
