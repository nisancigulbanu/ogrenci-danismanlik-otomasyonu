using System.Text;
using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Appointments;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Documents;
using OgrenciDanismanlik.Application.MeetingNotes;
using OgrenciDanismanlik.Application.Students;
using OgrenciDanismanlik.Application.Terms;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Archive;

public interface IArchiveService
{
    Task<ServiceResult<ArchiveSummary>> GetSummaryAsync(CancellationToken cancellationToken = default);

    Task<ServiceResult<ArchivePackage>> ExportZipAsync(
        string? academicYear, TermSeason? season, bool includeFormerStudents = true,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<ArchiveCategoryResetResult>> ArchiveClosedCategoriesAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Dönem / yıl sonu isteğe bağlı arşiv mekanizması.
/// Verileri otomatik sıfırlamaz; danışman veya bölüm başkanı istediğinde tüm öğrenci, görüşme notu ve belge
/// dosyalarını ZIP olarak indirir. Danışmanı değişmiş eski öğrencilerde en az yetki gereği yalnızca danışmanın
/// kendisinin yazdığı notlar dışa aktarılır.
/// </summary>
public class ArchiveService(
    IApplicationDbContext db,
    IStudentAccessPolicy accessPolicy,
    IStudentQueryService studentQuery,
    IStudentListExcelWriter studentExcel,
    IMeetingNoteExportService meetingNoteExport,
    IMeetingNoteExcelWriter meetingNoteExcel,
    IDepartmentAvailabilityService departmentAvailability,
    IDepartmentAvailabilityExcelWriter availabilityExcel,
    IDocumentStorage documentStorage,
    IZipArchiveWriter zipWriter,
    ITermCalendar termCalendar,
    ICurrentUser currentUser,
    IAuditLogger audit,
    IAppClock clock) : IArchiveService
{
    public async Task<ServiceResult<ArchiveSummary>> GetSummaryAsync(CancellationToken cancellationToken = default)
    {
        if (!IsAuthorized(out var isAdvisor, out var advisorId))
        {
            return Forbidden<ArchiveSummary>();
        }

        var terms = await LoadTermOptionsAsync(cancellationToken);
        var visibleIds = await accessPolicy.VisibleStudents().AsNoTracking()
            .Where(s => s.IsActive)
            .Select(s => s.Id)
            .ToListAsync(cancellationToken);

        var noteCount = visibleIds.Count == 0
            ? 0
            : await db.MeetingNotes.AsNoTracking().CountAsync(n => visibleIds.Contains(n.StudentId), cancellationToken);
        var documentCount = visibleIds.Count == 0
            ? 0
            : await db.Documents.AsNoTracking().CountAsync(d => visibleIds.Contains(d.StudentId), cancellationToken);

        var closedCategoryCount = 0;
        var formerStudents = new List<FormerAdviseeArchiveItem>();

        if (isAdvisor)
        {
            var today = clock.Today;
            closedCategoryCount = await db.DocumentCategories.AsNoTracking()
                .CountAsync(c => c.AdvisorId == advisorId && !c.IsArchived && (c.ClosedAt != null || c.ClosesOn < today),
                    cancellationToken);
            formerStudents = await LoadFormerStudentsAsync(advisorId, cancellationToken);
        }

        return ServiceResult<ArchiveSummary>.Ok(new ArchiveSummary(
            terms,
            visibleIds.Count,
            noteCount,
            documentCount,
            closedCategoryCount,
            formerStudents));
    }

    public async Task<ServiceResult<ArchivePackage>> ExportZipAsync(
        string? academicYear, TermSeason? season, bool includeFormerStudents = true,
        CancellationToken cancellationToken = default)
    {
        if (!IsAuthorized(out var isAdvisor, out var advisorId))
        {
            return Forbidden<ArchivePackage>();
        }

        var (from, to, termLabel, termError) = await ResolveRangeAsync(academicYear, season, cancellationToken);
        if (termError is not null)
        {
            return Fail<ArchivePackage>(ServiceError.Validation, termError);
        }

        var nowLocal = clock.LocalNow;
        var entries = new List<ZipArchiveEntryData>();

        var studentResult = await studentQuery.ExportAsync(new StudentListQuery(), cancellationToken);
        if (!studentResult.Succeeded)
        {
            return Fail<ArchivePackage>(studentResult.Error!.Value, studentResult.Message!);
        }
        entries.Add(new ZipArchiveEntryData("ogrenciler.xlsx", studentExcel.Write(studentResult.Value!, nowLocal)));

        var notesResult = await meetingNoteExport.ExportForListAsync(new StudentListQuery(), from, to, cancellationToken);
        if (!notesResult.Succeeded)
        {
            return Fail<ArchivePackage>(notesResult.Error!.Value, notesResult.Message!);
        }
        entries.Add(new ZipArchiveEntryData("gorusmeler.xlsx", meetingNoteExcel.Write(notesResult.Value!, nowLocal)));

        var formerNoteCount = 0;
        if (isAdvisor && includeFormerStudents)
        {
            var formerExport = await BuildFormerOwnNotesExportAsync(advisorId, from, to, cancellationToken);
            if (formerExport is not null)
            {
                formerNoteCount = formerExport.Notes.Count;
                entries.Add(new ZipArchiveEntryData("eski-ogrenciler-kendi-notlarim.xlsx", meetingNoteExcel.Write(formerExport, nowLocal)));
            }
        }

        if (!isAdvisor && currentUser.IsInRole(Roles.DepartmentAdmin))
        {
            var availability = await departmentAvailability.GetAsync(academicYear, season, cancellationToken);
            if (availability.Succeeded)
            {
                entries.Add(new ZipArchiveEntryData("gorusme-saatleri.xlsx", availabilityExcel.Write(availability.Value!, nowLocal)));
            }
        }

        var visibleIds = await accessPolicy.VisibleStudents().AsNoTracking()
            .Where(s => s.IsActive)
            .Select(s => s.Id)
            .ToListAsync(cancellationToken);

        var docsQuery = db.Documents.AsNoTracking()
            .Where(d => visibleIds.Contains(d.StudentId));
        if (from is { } f)
        {
            var fromUtc = TimeZoneInfo.ConvertTimeToUtc(f.ToDateTime(TimeOnly.MinValue), clock.TimeZone);
            docsQuery = docsQuery.Where(d => d.UploadedAt >= fromUtc);
        }
        if (to is { } t)
        {
            var toExclusiveUtc = TimeZoneInfo.ConvertTimeToUtc(t.AddDays(1).ToDateTime(TimeOnly.MinValue), clock.TimeZone);
            docsQuery = docsQuery.Where(d => d.UploadedAt < toExclusiveUtc);
        }

        var documents = visibleIds.Count == 0
            ? []
            : await docsQuery
                .OrderBy(d => d.Student.StudentNumber)
                .ThenBy(d => d.Id)
                .Select(d => new
                {
                    d.Id,
                    d.Student.StudentNumber,
                    d.Type,
                    CategoryName = d.DocumentCategory != null ? d.DocumentCategory.Name : null,
                    d.OriginalFileName,
                    d.StoredFileName
                })
                .ToListAsync(cancellationToken);

        var copiedDocs = 0;
        var missingFiles = 0;
        foreach (var doc in documents)
        {
            using var stream = documentStorage.OpenRead(doc.StoredFileName);
            if (stream is null)
            {
                missingFiles++;
                continue;
            }
            using var ms = new MemoryStream();
            await stream.CopyToAsync(ms, cancellationToken);
            var folder = SanitizeSegment(doc.Type == DocumentType.Category && !string.IsNullOrWhiteSpace(doc.CategoryName)
                ? doc.CategoryName!
                : DocumentTypeFolder(doc.Type));
            var safeFileName = SanitizeSegment(doc.OriginalFileName);
            entries.Add(new ZipArchiveEntryData($"belgeler/{folder}/{doc.StudentNumber}_{doc.Id}_{safeFileName}", ms.ToArray()));
            copiedDocs++;
        }

        var info = BuildReadmeText(nowLocal, termLabel, studentResult.Value!.Count, notesResult.Value!.Notes.Count,
            formerNoteCount, copiedDocs, missingFiles);
        entries.Add(new ZipArchiveEntryData("arsiv-bilgi.txt", Encoding.UTF8.GetBytes(info)));

        var slug = string.IsNullOrWhiteSpace(academicYear) || season is null
            ? "tum-donemler"
            : $"{academicYear}-{(season == TermSeason.Fall ? "guz" : "bahar")}";
        var fileName = $"danismanlik-arsiv-{slug}-{nowLocal:yyyyMMdd}.zip";

        await audit.LogAsync(AuditActions.ArchiveExported, currentUser.UserId, "Archive", null,
            details: $"dönem={termLabel}; {studentResult.Value.Count} öğrenci, {notesResult.Value.Notes.Count} not, {formerNoteCount} eski not, {copiedDocs} belge",
            cancellationToken: cancellationToken);

        return ServiceResult<ArchivePackage>.Ok(new ArchivePackage(fileName, zipWriter.Write(entries)));
    }

    public async Task<ServiceResult<ArchiveCategoryResetResult>> ArchiveClosedCategoriesAsync(CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsInRole(Roles.Advisor) || currentUser.AdvisorId is not { } advisorId)
        {
            return Fail<ArchiveCategoryResetResult>(ServiceError.Forbidden, "Belge kategorilerini yalnızca danışmanlar arşive kaldırabilir.");
        }

        var today = clock.Today;
        var now = clock.UtcNow;
        var targets = await db.DocumentCategories
            .Where(c => c.AdvisorId == advisorId && !c.IsArchived && (c.ClosedAt != null || c.ClosesOn < today))
            .ToListAsync(cancellationToken);

        foreach (var category in targets)
        {
            category.ClosedAt ??= now;
            category.IsArchived = true;
        }
        if (targets.Count > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        return ServiceResult<ArchiveCategoryResetResult>.Ok(new ArchiveCategoryResetResult(targets.Count));
    }

    private async Task<IReadOnlyList<ArchiveTermOption>> LoadTermOptionsAsync(CancellationToken cancellationToken)
    {
        var dbTerms = await db.Terms.AsNoTracking()
            .OrderByDescending(t => t.StartDate)
            .Select(t => new ArchiveTermOption(t.AcademicYear, t.Season, TermLabels.FormatAcademic(t.AcademicYear, t.Season), t.StartDate, t.EndDate))
            .ToListAsync(cancellationToken);
        if (dbTerms.Count > 0)
        {
            return dbTerms;
        }
        var current = await termCalendar.GetCurrentTermInfoAsync(cancellationToken);
        return current is null
            ? []
            : [new ArchiveTermOption(current.AcademicYear, current.Season, current.Label, current.StartDate, current.EndDate)];
    }

    private async Task<(DateOnly? From, DateOnly? To, string Label, string? Error)> ResolveRangeAsync(
        string? academicYear, TermSeason? season, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(academicYear) && season is null)
        {
            return (null, null, "Tüm dönemler", null);
        }
        if (string.IsNullOrWhiteSpace(academicYear) || season is null)
        {
            return (null, null, "", "Dönem arşivi için akademik yıl ve dönem birlikte seçilmelidir.");
        }
        var year = academicYear.Trim();
        var term = await db.Terms.AsNoTracking()
            .FirstOrDefaultAsync(t => t.AcademicYear == year && t.Season == season.Value, cancellationToken);
        if (term is null)
        {
            return (null, null, "", "Seçilen dönem sistemde bulunamadı.");
        }
        return (term.StartDate, term.EndDate, TermLabels.FormatAcademic(term.AcademicYear, term.Season), null);
    }

    private async Task<List<FormerAdviseeArchiveItem>> LoadFormerStudentsAsync(int advisorId, CancellationToken cancellationToken)
    {
        var ended = await db.AdvisorAssignments.AsNoTracking()
            .Where(a => a.AdvisorId == advisorId && a.EndDate != null)
            .Where(a => !db.AdvisorAssignments.Any(cur => cur.StudentId == a.StudentId && cur.AdvisorId == advisorId && cur.EndDate == null))
            .Select(a => new
            {
                a.StudentId,
                a.Student.StudentNumber,
                FullName = a.Student.FirstName + " " + a.Student.LastName,
                a.StartDate,
                EndDate = a.EndDate!.Value
            })
            .ToListAsync(cancellationToken);

        if (ended.Count == 0)
        {
            return [];
        }

        var studentIds = ended.Select(x => x.StudentId).Distinct().ToList();
        var ownCounts = await db.MeetingNotes.AsNoTracking()
            .Where(n => n.AdvisorId == advisorId && studentIds.Contains(n.StudentId))
            .GroupBy(n => n.StudentId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Key, g => g.Count, cancellationToken);

        return ended
            .GroupBy(x => x.StudentId)
            .Select(g =>
            {
                var latest = g.OrderByDescending(x => x.EndDate).First();
                return new FormerAdviseeArchiveItem(
                    latest.StudentId,
                    latest.StudentNumber,
                    latest.FullName,
                    g.Min(x => x.StartDate),
                    latest.EndDate,
                    ownCounts.GetValueOrDefault(latest.StudentId));
            })
            .OrderByDescending(x => x.AssignedUntil)
            .ThenBy(x => x.StudentNumber)
            .ToList();
    }

    private async Task<MeetingNoteExport?> BuildFormerOwnNotesExportAsync(
        int advisorId, DateOnly? from, DateOnly? to, CancellationToken cancellationToken)
    {
        var former = await LoadFormerStudentsAsync(advisorId, cancellationToken);
        if (former.Count == 0)
        {
            return null;
        }
        var studentIds = former.Select(f => f.StudentId).ToList();
        var notesQuery = db.MeetingNotes.AsNoTracking()
            .Where(n => n.AdvisorId == advisorId && studentIds.Contains(n.StudentId));
        if (from is { } f)
        {
            notesQuery = notesQuery.Where(n => n.MeetingDate >= f);
        }
        if (to is { } t)
        {
            notesQuery = notesQuery.Where(n => n.MeetingDate <= t);
        }

        var notes = await notesQuery
            .OrderBy(n => n.StudentId)
            .ThenBy(n => n.MeetingDate)
            .ThenBy(n => n.Id)
            .ToListAsync(cancellationToken);
        if (notes.Count == 0)
        {
            return null;
        }

        var students = await db.Students.AsNoTracking()
            .Where(s => studentIds.Contains(s.Id))
            .Select(s => new { s.Id, s.StudentNumber, s.FirstName, s.LastName, s.ClassYear })
            .ToDictionaryAsync(s => s.Id, cancellationToken);

        var rows = notes.Select(n =>
        {
            var s = students[n.StudentId];
            return new MeetingNoteExportRow(
                s.StudentNumber, $"{s.FirstName} {s.LastName}", s.ClassYear,
                n.MeetingDate, n.MeetingType, n.Topic, MeetingNote.FormatAuthor(n.AuthorTitle, n.AuthorFullName),
                n.Summary, n.Decision, n.NextStep, n.IsSharedWithStudent, n.RequiresFollowUp, n.FollowUpReason,
                n.NextMeetingDate, [], n.TopicTitle);
        }).ToList();

        var summary = former.Select(x =>
        {
            var own = notes.Where(n => n.StudentId == x.StudentId).ToList();
            return new MeetingNoteExportStudent(
                x.StudentNumber, x.FullName, "Önceki danışman (kendi notlarınız)", own.Count,
                own.Count == 0 ? null : own.Max(n => n.MeetingDate), false);
        }).ToList();

        return new MeetingNoteExport(rows, summary, from, to);
    }

    private static string BuildReadmeText(
        DateTime generatedLocal, string termLabel, int studentCount, int noteCount, int formerNoteCount,
        int docCount, int missingFiles)
    {
        var sb = new StringBuilder();
        sb.AppendLine("SELÇUK ÜNİVERSİTESİ — ÖĞRENCİ DANIŞMANLIK SİSTEMİ DÖNEM ARŞİVİ");
        sb.AppendLine($"Oluşturulma tarihi: {generatedLocal:dd.MM.yyyy HH:mm}");
        sb.AppendLine($"Kapsam / Dönem: {termLabel}");
        sb.AppendLine();
        sb.AppendLine("Paket içeriği:");
        sb.AppendLine($"- ogrenciler.xlsx: {studentCount} öğrenci");
        sb.AppendLine($"- gorusmeler.xlsx: {noteCount} görüşme notu");
        if (formerNoteCount > 0)
        {
            sb.AppendLine($"- eski-ogrenciler-kendi-notlarim.xlsx: danışmanı değişen eski öğrencilerdeki kendi yazdığınız {formerNoteCount} not");
        }
        sb.AppendLine($"- belgeler/: {docCount} belge dosyası");
        if (missingFiles > 0)
        {
            sb.AppendLine($"  (Not: diskte bulunamayan {missingFiles} dosya pakete dahil edilemedi.)");
        }
        sb.AppendLine();
        sb.AppendLine("6698 SAYILI KVKK UYARISI:");
        sb.AppendLine("Bu arşiv dosyası öğrencilere ait kişisel ve özel nitelikli kişisel veriler içerir.");
        sb.AppendLine("Veriler yalnızca akademik danışmanlık hizmetinin arşivlenmesi ve denetimi amacıyla");
        sb.AppendLine("yetkili personel tarafından saklanmalı, yetkisiz üçüncü kişilerle paylaşılmamalıdır.");
        return sb.ToString();
    }

    private static string DocumentTypeFolder(DocumentType type) => type switch
    {
        DocumentType.Internship => "Staj_Belgeleri",
        DocumentType.Petition => "Dilekceler",
        DocumentType.CourseExemption => "Ders_Muafiyet",
        DocumentType.Other => "Diger",
        _ => "Belgeler"
    };

    private static string SanitizeSegment(string value)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var cleaned = new string(value.Trim().Select(ch => invalid.Contains(ch) || ch is '/' or '\\' ? '_' : ch).ToArray());
        while (cleaned.Contains("..", StringComparison.Ordinal))
        {
            cleaned = cleaned.Replace("..", "_", StringComparison.Ordinal);
        }
        return string.IsNullOrWhiteSpace(cleaned) ? "dosya" : cleaned;
    }

    private bool IsAuthorized(out bool isAdvisor, out int advisorId)
    {
        if (currentUser.IsInRole(Roles.Advisor) && currentUser.AdvisorId is { } id)
        {
            isAdvisor = true;
            advisorId = id;
            return true;
        }
        if (currentUser.IsInRole(Roles.DepartmentAdmin))
        {
            isAdvisor = false;
            advisorId = 0;
            return true;
        }
        isAdvisor = false;
        advisorId = 0;
        return false;
    }

    private static ServiceResult<T> Forbidden<T>() =>
        Fail<T>(ServiceError.Forbidden, "Dönem arşivi yalnızca danışmanlar ve bölüm başkanı içindir.");

    private static ServiceResult<T> Fail<T>(ServiceError error, string message) => ServiceResult<T>.Fail(error, message);
}
