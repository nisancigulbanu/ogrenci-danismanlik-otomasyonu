using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.MeetingNotes;
using OgrenciDanismanlik.Application.Students;
using OgrenciDanismanlik.Domain;

namespace OgrenciDanismanlik.Api.Controllers;

/// <summary>
/// Danışmanlık görüşme notları. Rol kontrolü burada kaba olarak yapılır; asıl kurallar (aktif danışman,
/// yalnızca paylaşılan notlar, notun yazarı, 24 saatlik silme süresi) MeetingNoteService'tedir.
/// Not: sınıf ve metot üzerindeki [Authorize] nitelikleri VE ile birleştiği için roller her metotta ayrı yazılır.
/// </summary>
public class MeetingNotesController(
    IMeetingNoteService notes, IMeetingNoteExportService exporter, IMeetingNoteExcelWriter excel, IAppClock clock,
    IMeetingMinutesService minutes) : ApiControllerBase
{
    /// <summary>Tek görüşmenin tutanağı (PDF, okul logolu) — Salı revizyonu, madde 4.</summary>
    [HttpGet("api/meeting-notes/{id:int}/minutes")]
    [Authorize(Roles = $"{Roles.Advisor},{Roles.DepartmentAdmin}")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK, "application/pdf")]
    public async Task<ActionResult> Minutes(int id, CancellationToken cancellationToken) =>
        ToMinutesFile(await minutes.ForNoteAsync(id, cancellationToken));

    /// <summary>Öğrencinin tüm görüşme tutanakları: tek PDF (her görüşme ayrı sayfada) ya da format=zip ile ayrı PDF'ler.</summary>
    [HttpGet("api/students/{studentId:int}/meeting-notes/minutes")]
    [Authorize(Roles = $"{Roles.Advisor},{Roles.DepartmentAdmin}")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK, "application/pdf")]
    public async Task<ActionResult> AllMinutes(int studentId, [FromQuery] string? format, CancellationToken cancellationToken) =>
        ToMinutesFile(await minutes.ForStudentAsync(studentId, string.Equals(format, "zip", StringComparison.OrdinalIgnoreCase), cancellationToken));

    private ActionResult ToMinutesFile(ServiceResult<MeetingMinutesFile> result)
    {
        if (!result.Succeeded)
        {
            return FromResult(result).Result!;
        }
        // Kişisel veri: tarayıcı/ara sunucu önbelleğinde kalmasın
        Response.Headers.CacheControl = "private, no-store";
        return File(result.Value!.Content, result.Value.ContentType, result.Value.FileName);
    }

    private const string XlsxContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    /// <summary>
    /// Görüşmeleri Excel'e aktarır (8.4): öğrenci listesiyle aynı filtre parametreleri (hazır filtreler ve c koşulları) ve
    /// aynı öğrenci sırası; from/to (yyyy-MM-dd, isteğe bağlı) görüşme tarihi aralığı. Not metinleri dosyaya girer.
    /// Yalnızca danışman (aktif öğrencileri) ve bölüm yetkilisi (bölümü). Dışa aktarma kayda geçer.
    /// </summary>
    [HttpGet("api/students/meeting-notes/export")]
    [Authorize(Roles = $"{Roles.Advisor},{Roles.DepartmentAdmin}")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK, XlsxContentType)]
    public async Task<ActionResult> ExportForList([FromQuery] StudentListQuery query, [FromQuery(Name = "c")] string[]? c,
        [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken cancellationToken)
    {
        query.SetConditions(c);
        return ToFile(await exporter.ExportForListAsync(query, from, to, cancellationToken), "gorusmeler");
    }

    /// <summary>Tek öğrencinin görüşmelerini Excel'e aktarır (8.4); from/to isteğe bağlı görüşme tarihi aralığı.</summary>
    [HttpGet("api/students/{studentId:int}/meeting-notes/export")]
    [Authorize(Roles = $"{Roles.Advisor},{Roles.DepartmentAdmin}")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK, XlsxContentType)]
    public async Task<ActionResult> ExportForStudent(int studentId, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
        CancellationToken cancellationToken)
    {
        var result = await exporter.ExportForStudentAsync(studentId, from, to, cancellationToken);
        var prefix = result.Value?.Students.FirstOrDefault()?.StudentNumber is { } number ? $"gorusmeler-{number}" : "gorusmeler";
        return ToFile(result, prefix);
    }

    private ActionResult ToFile(ServiceResult<MeetingNoteExport> result, string prefix)
    {
        if (!result.Succeeded)
        {
            return FromResult(result).Result!;
        }
        var now = clock.LocalNow;
        var bytes = excel.Write(result.Value!, now);
        Response.Headers.CacheControl = "private, no-store";
        return File(bytes, XlsxContentType, $"{prefix}-{now:yyyy-MM-dd-HHmm}.xlsx");
    }

    /// <summary>
    /// Öğrencinin tüm görüşme notları (eski danışmanlarınınkiler dahil), en yeni önce. Öğrencinin aktif danışmanı ve
    /// bölüm yetkilisi (kendi bölümü, salt okunur) görebilir.
    /// </summary>
    [HttpGet("api/students/{studentId:int}/meeting-notes")]
    [Authorize(Roles = $"{Roles.Advisor},{Roles.DepartmentAdmin}")]
    public async Task<ActionResult<MeetingNoteList>> List(
        int studentId, CancellationToken cancellationToken, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) =>
        FromResult(await notes.ListAsync(studentId, page, pageSize, cancellationToken));

    /// <summary>Giriş yapmış öğrencinin kendisiyle paylaşılan notları, en yeni önce (takip ve uyarı bilgisi içermez).</summary>
    [HttpGet("api/student/meeting-notes")]
    [Authorize(Roles = Roles.Student)]
    public async Task<ActionResult<SharedNoteList>> ListShared(
        CancellationToken cancellationToken, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) =>
        FromResult(await notes.ListSharedForCurrentStudentAsync(page, pageSize, cancellationToken));

    /// <summary>Yeni görüşme notu (yalnızca öğrencinin aktif danışmanı).</summary>
    [HttpPost("api/students/{studentId:int}/meeting-notes")]
    [Authorize(Roles = Roles.Advisor)]
    [ProducesResponseType(StatusCodes.Status201Created)]
    public async Task<ActionResult<MeetingNoteItem>> Create(int studentId, MeetingNoteRequest request, CancellationToken cancellationToken) =>
        FromCreatedResult(await notes.CreateAsync(studentId, request, cancellationToken), note => $"/api/meeting-notes/{note.Id}");

    /// <summary>Notu düzenler (yalnızca yazan danışman, öğrencinin hâlâ aktif danışmanıysa).</summary>
    [HttpPut("api/meeting-notes/{id:int}")]
    [Authorize(Roles = Roles.Advisor)]
    public async Task<ActionResult<MeetingNoteItem>> Update(int id, MeetingNoteRequest request, CancellationToken cancellationToken) =>
        FromResult(await notes.UpdateAsync(id, request, cancellationToken));

    /// <summary>Notu kalıcı siler (yalnızca yazan danışman, oluşturduktan sonraki 24 saat içinde).</summary>
    [HttpDelete("api/meeting-notes/{id:int}")]
    [Authorize(Roles = Roles.Advisor)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<ActionResult> Delete(int id, CancellationToken cancellationToken) =>
        FromNoContentResult(await notes.DeleteAsync(id, cancellationToken));
}
