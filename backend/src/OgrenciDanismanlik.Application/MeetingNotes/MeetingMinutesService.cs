using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Archive;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Students;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.MeetingNotes;

/// <summary>Tutanağa yazılacak tek görüşme.</summary>
public sealed record MeetingMinutesNote(
    int Id,
    DateOnly MeetingDate,
    MeetingType MeetingType,
    MeetingTopic Topic,
    string? TopicTitle,
    string AuthorName,
    string Summary,
    string? Decision,
    string? NextStep,
    bool RequiresFollowUp,
    string? FollowUpReason,
    DateOnly? NextMeetingDate,
    IReadOnlyList<string> DiscussedAlerts);

/// <summary>Öğrencinin görüşme tutanakları: üst bilgi (fakülte, bölüm, öğrenci) ve görüşmeler (eskiden yeniye).</summary>
public sealed record MeetingMinutes(
    string FacultyName,
    string DepartmentName,
    string StudentNumber,
    string StudentName,
    int ClassYear,
    string? CurrentAdvisorName,
    IReadOnlyList<MeetingMinutesNote> Notes);

/// <summary>İndirilecek tutanak dosyası (PDF ya da ZIP).</summary>
public sealed record MeetingMinutesFile(byte[] Content, string ContentType, string FileName);

/// <summary>Görüşme tutanağı PDF'i (Infrastructure, QuestPDF; okul logosuyla). Her görüşme ayrı sayfada başlar.</summary>
public interface IMeetingMinutesPdfWriter
{
    byte[] Write(MeetingMinutes minutes, DateTime generatedAtLocal);
}

public interface IMeetingMinutesService
{
    /// <summary>Tek görüşmenin tutanağı (PDF).</summary>
    Task<ServiceResult<MeetingMinutesFile>> ForNoteAsync(int noteId, CancellationToken cancellationToken = default);

    /// <summary>Öğrencinin tüm görüşme tutanakları: tek PDF (her görüşme ayrı sayfa) ya da her biri ayrı PDF olan ZIP.</summary>
    Task<ServiceResult<MeetingMinutesFile>> ForStudentAsync(int studentId, bool zip, CancellationToken cancellationToken = default);
}

/// <summary>
/// Görüşme tutanakları (Salı revizyonu, madde 4): öğrenci detayındaki her görüşme notundan doğrudan "Tutanak indir
/// (PDF)" ve tüm tutanakları tek tıkla PDF / ZIP indirme. Görüşme notlarını görebilen kişi (öğrencinin aktif danışmanı,
/// bölüm başkanı) indirebilir; erişim IStudentAccessPolicy ile denetlenir. Dosya cihazdan çıktığı için kayda geçer.
/// </summary>
public class MeetingMinutesService(
    IApplicationDbContext db,
    IStudentAccessPolicy accessPolicy,
    IMeetingMinutesPdfWriter pdfWriter,
    IZipArchiveWriter zipWriter,
    ICurrentUser currentUser,
    IAuditLogger audit,
    IAppClock clock) : IMeetingMinutesService
{
    private const string PdfType = "application/pdf";
    private const string ZipType = "application/zip";

    public async Task<ServiceResult<MeetingMinutesFile>> ForNoteAsync(int noteId, CancellationToken cancellationToken = default)
    {
        var studentId = await db.MeetingNotes.AsNoTracking()
            .Where(n => n.Id == noteId)
            .Select(n => (int?)n.StudentId)
            .SingleOrDefaultAsync(cancellationToken);
        if (studentId is null)
        {
            return Fail(ServiceError.NotFound, "Görüşme notu bulunamadı.");
        }
        if (await CheckAccessAsync(studentId.Value, cancellationToken) is { } denied)
        {
            return denied;
        }

        var minutes = await LoadAsync(studentId.Value, noteId, cancellationToken);
        var note = minutes.Notes.Single();
        await LogAsync(studentId.Value, $"tutanak PDF: görüşme {noteId}", cancellationToken);
        return ServiceResult<MeetingMinutesFile>.Ok(new MeetingMinutesFile(
            pdfWriter.Write(minutes, clock.LocalNow), PdfType, FileName(minutes, note)));
    }

    public async Task<ServiceResult<MeetingMinutesFile>> ForStudentAsync(int studentId, bool zip, CancellationToken cancellationToken = default)
    {
        if (await CheckAccessAsync(studentId, cancellationToken) is { } denied)
        {
            return denied;
        }
        var minutes = await LoadAsync(studentId, null, cancellationToken);
        if (minutes.Notes.Count == 0)
        {
            return Fail(ServiceError.NotFound, "Bu öğrencinin görüşme notu yok.");
        }

        var now = clock.LocalNow;
        await LogAsync(studentId, $"tüm tutanaklar ({(zip ? "ZIP" : "PDF")}): {minutes.Notes.Count} görüşme", cancellationToken);
        if (!zip)
        {
            return ServiceResult<MeetingMinutesFile>.Ok(new MeetingMinutesFile(
                pdfWriter.Write(minutes, now), PdfType, $"gorusme-tutanaklari-{minutes.StudentNumber}.pdf"));
        }
        var entries = minutes.Notes
            .Select(note => new ZipArchiveEntryData(FileName(minutes, note), pdfWriter.Write(minutes with { Notes = [note] }, now)))
            .ToList();
        return ServiceResult<MeetingMinutesFile>.Ok(new MeetingMinutesFile(
            zipWriter.Write(entries), ZipType, $"gorusme-tutanaklari-{minutes.StudentNumber}.zip"));
    }

    /// <summary>Yalnızca danışman ve bölüm başkanı; öğrenciye erişimi IStudentAccessPolicy belirler.</summary>
    private async Task<ServiceResult<MeetingMinutesFile>?> CheckAccessAsync(int studentId, CancellationToken cancellationToken)
    {
        if (!currentUser.IsInRole(Roles.Advisor) && !currentUser.IsInRole(Roles.DepartmentAdmin))
        {
            return Fail(ServiceError.Forbidden, "Görüşme tutanakları yalnızca danışmanlar ve bölüm başkanı içindir.");
        }
        return await accessPolicy.CheckDetailAccessAsync(studentId, cancellationToken) switch
        {
            StudentAccessResult.Allowed => null,
            StudentAccessResult.NotFound => Fail(ServiceError.NotFound, "Öğrenci bulunamadı."),
            _ => Fail(ServiceError.Forbidden, "Bu öğrencinin görüşme notlarına erişim yetkiniz yok.")
        };
    }

    private async Task<MeetingMinutes> LoadAsync(int studentId, int? noteId, CancellationToken cancellationToken)
    {
        var student = await db.Students.AsNoTracking()
            .Where(s => s.Id == studentId)
            .Select(s => new
            {
                s.StudentNumber, s.FirstName, s.LastName, s.ClassYear, s.Department.Name, s.Department.FacultyName,
                Advisor = s.AdvisorAssignments
                    .Where(a => a.EndDate == null)
                    .Select(a => a.Advisor.Title + " " + a.Advisor.FirstName + " " + a.Advisor.LastName)
                    .FirstOrDefault()
            })
            .SingleAsync(cancellationToken);

        var notes = await db.MeetingNotes.AsNoTracking()
            .Where(n => n.StudentId == studentId && (noteId == null || n.Id == noteId))
            .OrderBy(n => n.MeetingDate).ThenBy(n => n.Id)
            .ToListAsync(cancellationToken);
        var noteIds = notes.Select(n => n.Id).ToList();
        var alerts = (await db.Alerts.AsNoTracking()
                .Where(a => a.DiscussedInMeetingNoteId != null && noteIds.Contains(a.DiscussedInMeetingNoteId.Value))
                .OrderBy(a => a.Id)
                .Select(a => new { NoteId = a.DiscussedInMeetingNoteId!.Value, a.Type, a.Term.AcademicYear, a.Term.Season })
                .ToListAsync(cancellationToken))
            .ToLookup(a => a.NoteId, a => $"{(a.Type == AlertType.LowGpa ? "Düşük GANO" : a.Type.ToString())} ({TermLabels.Format(a.AcademicYear, a.Season)})");

        return new MeetingMinutes(
            student.FacultyName, student.Name, student.StudentNumber, $"{student.FirstName} {student.LastName}",
            student.ClassYear, student.Advisor,
            notes.Select(n => new MeetingMinutesNote(
                n.Id, n.MeetingDate, n.MeetingType, n.Topic, n.TopicTitle, MeetingNote.FormatAuthor(n.AuthorTitle, n.AuthorFullName),
                n.Summary, n.Decision, n.NextStep, n.RequiresFollowUp, n.FollowUpReason, n.NextMeetingDate,
                alerts[n.Id].ToList())).ToList());
    }

    // KVKK: kimin hangi öğrencinin tutanağını aldığı kayda geçer (not metinleri değil)
    private Task LogAsync(int studentId, string details, CancellationToken cancellationToken) =>
        audit.LogAsync(AuditActions.MeetingNotesExported, currentUser.UserId, nameof(MeetingNote), studentId.ToString(),
            details: details, cancellationToken: cancellationToken);

    private static string FileName(MeetingMinutes minutes, MeetingMinutesNote note) =>
        $"gorusme-tutanagi-{minutes.StudentNumber}-{note.MeetingDate:yyyy-MM-dd}-{note.Id}.pdf";

    private static ServiceResult<MeetingMinutesFile> Fail(ServiceError error, string message) =>
        ServiceResult<MeetingMinutesFile>.Fail(error, message);
}
