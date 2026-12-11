using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Students;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.MeetingNotes;

public interface IMeetingNoteExportService
{
    /// <summary>Öğrenci listesindeki filtrelere (hazır ve özel) uyan öğrencilerin, aralıktaki görüşmeleri.</summary>
    Task<ServiceResult<MeetingNoteExport>> ExportForListAsync(
        StudentListQuery query, DateOnly? from, DateOnly? to, CancellationToken cancellationToken = default);

    /// <summary>Tek öğrencinin aralıktaki görüşmeleri (öğrenci detayındaki görüşme notları kartından).</summary>
    Task<ServiceResult<MeetingNoteExport>> ExportForStudentAsync(
        int studentId, DateOnly? from, DateOnly? to, CancellationToken cancellationToken = default);
}

/// <summary>
/// Görüşmeleri Excel'e aktarma (8.4). Kim neyi alır, ekrandaki zaman çizelgesiyle aynıdır: danışman aktif öğrencilerinin
/// (önceki danışmanların yazdıkları dahil), bölüm başkanı bölümünün tüm notlarını alır; öğrenci ve sistem yöneticisi
/// alamaz. Öğrenci seçimi öğrenci listesinin filtresinden gelir (IStudentQueryService), böylece dosyadaki öğrenciler
/// ekrandakilerle aynıdır. İşlem kaydına sayılar, aralık ve filtreler yazılır; not metinleri yazılmaz.
/// </summary>
public class MeetingNoteExportService(
    IApplicationDbContext db,
    IStudentQueryService studentQuery,
    IStudentAccessPolicy accessPolicy,
    ICurrentUser currentUser,
    IAuditLogger audit) : IMeetingNoteExportService
{
    public async Task<ServiceResult<MeetingNoteExport>> ExportForListAsync(
        StudentListQuery query, DateOnly? from, DateOnly? to, CancellationToken cancellationToken = default)
    {
        var denied = CheckRoleAndRange(from, to);
        if (denied is not null)
        {
            return denied;
        }
        var selected = await studentQuery.SelectStudentIdsAsync(query, cancellationToken);
        if (!selected.Succeeded)
        {
            return ServiceResult<MeetingNoteExport>.Fail(selected.Error!.Value, selected.Message!);
        }
        return await BuildAsync(selected.Value!, from, to, null,
            $"filtreler: {StudentQueryService.DescribeFilters(query)}", cancellationToken);
    }

    public async Task<ServiceResult<MeetingNoteExport>> ExportForStudentAsync(
        int studentId, DateOnly? from, DateOnly? to, CancellationToken cancellationToken = default)
    {
        var denied = CheckRoleAndRange(from, to);
        if (denied is not null)
        {
            return denied;
        }
        switch (await accessPolicy.CheckDetailAccessAsync(studentId, cancellationToken))
        {
            case StudentAccessResult.NotFound:
                return Fail(ServiceError.NotFound, "Öğrenci bulunamadı.");
            case StudentAccessResult.Forbidden:
                return Fail(ServiceError.Forbidden, "Bu öğrencinin görüşme notlarına erişim yetkiniz yok.");
        }
        return await BuildAsync([studentId], from, to, studentId, "tek öğrenci", cancellationToken);
    }

    private ServiceResult<MeetingNoteExport>? CheckRoleAndRange(DateOnly? from, DateOnly? to)
    {
        if (!currentUser.IsInRole(Roles.Advisor) && !currentUser.IsInRole(Roles.DepartmentAdmin))
        {
            return Fail(ServiceError.Forbidden, "Görüşmeleri Excel'e aktarma yalnızca danışmanlar ve bölüm yetkilisi içindir.");
        }
        return MeetingNoteExportRules.ValidateRange(from, to) is { } message ? Fail(ServiceError.Validation, message) : null;
    }

    private async Task<ServiceResult<MeetingNoteExport>> BuildAsync(
        IReadOnlyList<int> studentIds, DateOnly? from, DateOnly? to, int? singleStudentId, string scope,
        CancellationToken cancellationToken)
    {
        var ids = studentIds.ToList();
        var notesQuery = db.MeetingNotes.AsNoTracking().Where(n => ids.Contains(n.StudentId));
        if (from is { } f)
        {
            notesQuery = notesQuery.Where(n => n.MeetingDate >= f);
        }
        if (to is { } t)
        {
            notesQuery = notesQuery.Where(n => n.MeetingDate <= t);
        }

        // Sunucuyu koruyan sınır: önce say, sonra yükle
        if (MeetingNoteExportRules.ValidateCount(await notesQuery.CountAsync(cancellationToken)) is { } tooMany)
        {
            return Fail(ServiceError.Validation, tooMany);
        }
        var notes = await notesQuery.ToListAsync(cancellationToken);

        var students = await db.Students.AsNoTracking()
            .Where(s => ids.Contains(s.Id))
            .Select(s => new
            {
                s.Id, s.StudentNumber, s.FirstName, s.LastName, s.ClassYear,
                AdvisorName = s.AdvisorAssignments
                    .Where(a => a.EndDate == null)
                    .Select(a => a.Advisor.Title + " " + a.Advisor.FirstName + " " + a.Advisor.LastName)
                    .FirstOrDefault()
            })
            .ToDictionaryAsync(s => s.Id, cancellationToken);
        var attentionIds = (await db.Students.AsNoTracking()
            .Where(s => ids.Contains(s.Id))
            .Where(StudentAttention.RequiresAttention(db))
            .Select(s => s.Id)
            .ToListAsync(cancellationToken)).ToHashSet();

        var noteIds = notes.Select(n => n.Id).ToList();
        var alerts = noteIds.Count == 0
            ? Array.Empty<(int NoteId, string Label)>().ToLookup(x => x.NoteId, x => x.Label)
            : (await db.Alerts.AsNoTracking()
                .Where(a => a.DiscussedInMeetingNoteId != null && noteIds.Contains(a.DiscussedInMeetingNoteId.Value))
                .OrderBy(a => a.Id)
                .Select(a => new { NoteId = a.DiscussedInMeetingNoteId!.Value, a.Type, a.Term.AcademicYear, a.Term.Season })
                .ToListAsync(cancellationToken))
            .ToLookup(a => a.NoteId, a => $"{AlertLabel(a.Type)} ({TermLabels.Format(a.AcademicYear, a.Season)})");

        // Sıra: öğrenciler listedeki sırayla, her öğrencinin görüşmeleri eskiden yeniye
        var position = ids.Select((id, index) => (id, index)).ToDictionary(x => x.id, x => x.index);
        var rows = notes
            .OrderBy(n => position[n.StudentId]).ThenBy(n => n.MeetingDate).ThenBy(n => n.Id)
            .Select(n =>
            {
                var s = students[n.StudentId];
                return new MeetingNoteExportRow(
                    s.StudentNumber, $"{s.FirstName} {s.LastName}", s.ClassYear,
                    n.MeetingDate, n.MeetingType, n.Topic, MeetingNote.FormatAuthor(n.AuthorTitle, n.AuthorFullName),
                    n.Summary, n.Decision, n.NextStep, n.IsSharedWithStudent, n.RequiresFollowUp, n.FollowUpReason,
                    n.NextMeetingDate, alerts[n.Id].ToList(), n.TopicTitle);
            })
            .ToList();

        var byStudent = notes.ToLookup(n => n.StudentId);
        var summary = ids.Where(students.ContainsKey).Select(id =>
        {
            var s = students[id];
            var own = byStudent[id].ToList();
            return new MeetingNoteExportStudent(
                s.StudentNumber, $"{s.FirstName} {s.LastName}", s.AdvisorName, own.Count,
                own.Count == 0 ? null : own.Max(n => n.MeetingDate), attentionIds.Contains(id));
        }).ToList();

        // KVKK: dosya cihazdan çıkar; kimin neyi aldığı kayda geçer (not metinleri değil, sayılar ve ölçütler)
        await audit.LogAsync(AuditActions.MeetingNotesExported, currentUser.UserId, nameof(MeetingNote),
            singleStudentId?.ToString(),
            details: $"{rows.Count} görüşme, {summary.Count} öğrenci; aralık: {MeetingNoteExportRules.DescribeRange(from, to)}; {scope}",
            cancellationToken: cancellationToken);
        return ServiceResult<MeetingNoteExport>.Ok(new MeetingNoteExport(rows, summary, from, to));
    }

    private static string AlertLabel(AlertType type) => type switch
    {
        AlertType.LowGpa => "Düşük GANO",
        _ => type.ToString()
    };

    private static ServiceResult<MeetingNoteExport> Fail(ServiceError error, string message) =>
        ServiceResult<MeetingNoteExport>.Fail(error, message);
}
