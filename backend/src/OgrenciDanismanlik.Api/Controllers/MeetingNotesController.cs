using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OgrenciDanismanlik.Application.MeetingNotes;
using OgrenciDanismanlik.Domain;

namespace OgrenciDanismanlik.Api.Controllers;

/// <summary>
/// Danışmanlık görüşme notları. Rol kontrolü burada kaba olarak yapılır; asıl kurallar (aktif danışman,
/// yalnızca paylaşılan notlar, notun yazarı, 24 saatlik silme süresi) MeetingNoteService'tedir.
/// Not: sınıf ve metot üzerindeki [Authorize] nitelikleri VE ile birleştiği için roller her metotta ayrı yazılır.
/// </summary>
public class MeetingNotesController(IMeetingNoteService notes) : ApiControllerBase
{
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
