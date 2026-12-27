using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Documents;
using OgrenciDanismanlik.Application.Students;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;

namespace OgrenciDanismanlik.Application.Archive;

public interface IStudentArchiveService
{
    Task<ServiceResult<PagedResult<ArchivedStudentItem>>> ListAsync(ArchivedStudentQuery query, CancellationToken cancellationToken = default);

    Task<ServiceResult<ArchivedStudentDetail>> GetAsync(int studentId, CancellationToken cancellationToken = default);

    Task<ServiceResult<ArchivedDocumentFile>> DownloadDocumentAsync(int studentId, int documentId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Arşiv sekmesi (Salı revizyonu, madde 2): mezun / kaydı silinmiş öğrenciler ana listeden çıkar, burada salt okunur
/// görünür. ZIP indirmeye gerek kalmadan danışman kendi eski öğrencilerini, bölüm başkanı bölümün tüm arşivini görür.
/// Bu servis yalnızca okur; arşivdeki öğrenci için hiçbir yazma işlemi yoktur.
/// </summary>
public class StudentArchiveService(
    IApplicationDbContext db,
    IStudentAccessPolicy accessPolicy,
    IDocumentStorage documentStorage,
    ICurrentUser currentUser,
    IAuditLogger audit,
    IAppClock clock) : IStudentArchiveService
{
    private const int MaxPageSize = 100;

    public async Task<ServiceResult<PagedResult<ArchivedStudentItem>>> ListAsync(
        ArchivedStudentQuery query, CancellationToken cancellationToken = default)
    {
        if (query.Page < 1 || query.PageSize is < 1 or > MaxPageSize)
        {
            return ServiceResult<PagedResult<ArchivedStudentItem>>.Fail(ServiceError.Validation,
                $"Sayfa 1'den, sayfa boyutu 1–{MaxPageSize} arasında olmalıdır.");
        }

        var students = accessPolicy.ArchivedStudents().AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            students = students.Where(s =>
                s.StudentNumber.Contains(term) ||
                EF.Functions.Collate(s.FirstName + " " + s.LastName, StudentQueryService.TurkishCollation).Contains(term));
        }
        if (query.Status is { } status)
        {
            students = students.Where(s => s.Status == status);
        }

        var total = await students.CountAsync(cancellationToken);
        var advisorId = CurrentAdvisorId();
        var rows = await students
            .OrderBy(s => s.StudentNumber)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(s => new
            {
                s.Id, s.StudentNumber, s.FirstName, s.LastName, s.Status, s.IsActive, s.ClassYear, s.Gpa,
                // Danışman için kendi son ataması, bölüm başkanı için öğrencinin son ataması
                Last = s.AdvisorAssignments
                    .Where(a => advisorId == null || a.AdvisorId == advisorId)
                    .OrderByDescending(a => a.StartDate).ThenByDescending(a => a.Id)
                    .Select(a => new { Name = a.Advisor.Title + " " + a.Advisor.FirstName + " " + a.Advisor.LastName, a.EndDate })
                    .FirstOrDefault()
            })
            .ToListAsync(cancellationToken);

        var items = rows.Select(r => new ArchivedStudentItem(
            r.Id, r.StudentNumber, $"{r.FirstName} {r.LastName}", r.Status, !r.IsActive, r.ClassYear, r.Gpa,
            r.Last?.Name, r.Last?.EndDate)).ToList();
        return ServiceResult<PagedResult<ArchivedStudentItem>>.Ok(new PagedResult<ArchivedStudentItem>(items, total, query.Page, query.PageSize));
    }

    public async Task<ServiceResult<ArchivedStudentDetail>> GetAsync(int studentId, CancellationToken cancellationToken = default)
    {
        if (await CheckAccessAsync<ArchivedStudentDetail>(studentId, cancellationToken) is { } denied)
        {
            return denied;
        }

        var advisorId = CurrentAdvisorId();
        var student = await db.Students.AsNoTracking()
            .Where(s => s.Id == studentId)
            .Select(s => new
            {
                s.Id, s.StudentNumber, s.FirstName, s.LastName, s.Status, s.IsActive, s.ClassYear, s.Gpa,
                s.Email, s.EnrolledOn, s.TotalEcts, DepartmentName = s.Department.Name
            })
            .SingleAsync(cancellationToken);

        var assignments = await db.AdvisorAssignments.AsNoTracking()
            .Where(a => a.StudentId == studentId)
            .OrderByDescending(a => a.StartDate).ThenByDescending(a => a.Id)
            .Select(a => new
            {
                a.AdvisorId,
                Item = new ArchivedAssignmentItem(a.Advisor.Title + " " + a.Advisor.FirstName + " " + a.Advisor.LastName,
                    a.StartDate, a.EndDate)
            })
            .ToListAsync(cancellationToken);
        var last = assignments.FirstOrDefault(a => advisorId == null || a.AdvisorId == advisorId)?.Item;

        // En az yetki: danışman yalnızca kendi notlarını görür
        var notes = await db.MeetingNotes.AsNoTracking()
            .Where(n => n.StudentId == studentId && (advisorId == null || n.AdvisorId == advisorId))
            .OrderByDescending(n => n.MeetingDate).ThenByDescending(n => n.Id)
            .Select(n => new ArchivedMeetingNoteItem(n.Id, n.MeetingDate, n.MeetingType, n.Topic, n.TopicTitle, n.Summary,
                n.Decision, n.NextStep, n.AuthorTitle + " " + n.AuthorFullName))
            .ToListAsync(cancellationToken);

        var documents = await VisibleDocuments(studentId, await DocumentCutoffUtcAsync(studentId, advisorId, cancellationToken))
            .OrderByDescending(d => d.UploadedAt).ThenByDescending(d => d.Id)
            .Select(d => new ArchivedDocumentItem(d.Id, d.Type, d.DocumentCategory != null ? d.DocumentCategory.Name : null,
                d.OriginalFileName, d.SizeBytes, d.Status, d.UploadedAt))
            .ToListAsync(cancellationToken);

        await audit.LogAsync(AuditActions.StudentViewed, currentUser.UserId, nameof(Student), studentId.ToString(),
            details: "Arşiv kaydı", cancellationToken: cancellationToken);

        return ServiceResult<ArchivedStudentDetail>.Ok(new ArchivedStudentDetail(
            new ArchivedStudentItem(student.Id, student.StudentNumber, $"{student.FirstName} {student.LastName}", student.Status,
                !student.IsActive, student.ClassYear, student.Gpa, last?.AdvisorName, last?.EndDate),
            student.DepartmentName,
            student.Email,
            student.EnrolledOn,
            student.TotalEcts,
            advisorId is not null,
            assignments.Select(a => a.Item).ToList(),
            notes,
            documents));
    }

    public async Task<ServiceResult<ArchivedDocumentFile>> DownloadDocumentAsync(
        int studentId, int documentId, CancellationToken cancellationToken = default)
    {
        if (await CheckAccessAsync<ArchivedDocumentFile>(studentId, cancellationToken) is { } denied)
        {
            return denied;
        }
        // Danışmanın dönemi bittikten sonra yüklenen belge, adresi bilinse de "bulunamadı" sayılır
        var cutoff = await DocumentCutoffUtcAsync(studentId, CurrentAdvisorId(), cancellationToken);
        var document = await VisibleDocuments(studentId, cutoff)
            .SingleOrDefaultAsync(d => d.Id == documentId, cancellationToken);
        var stream = document is null ? null : documentStorage.OpenRead(document.StoredFileName);
        if (document is null || stream is null)
        {
            return ServiceResult<ArchivedDocumentFile>.Fail(ServiceError.NotFound, "Belge bulunamadı.");
        }

        // Öğrenci verisinin görüntülenmesi loglanır (KVKK); dosya adı yazılmaz
        await audit.LogAsync(AuditActions.DocumentDownloaded, currentUser.UserId, nameof(Document), document.Id.ToString(),
            details: $"StudentId={studentId}; arşiv", cancellationToken: cancellationToken);
        return ServiceResult<ArchivedDocumentFile>.Ok(new ArchivedDocumentFile(stream, document.ContentType, document.OriginalFileName));
    }

    /// <summary>
    /// Arşivdeki belge yetkisi (grup kararı, 17 Ara 2026): danışman yalnızca bu öğrenciyle son danışmanlık döneminin
    /// bittiği günün sonuna kadar yüklenen belgeleri görür. Son danışmanın dönemi kaydın bitişiyle kapandığı için o
    /// tüm belgeleri görür; önceki danışmanlar kendilerinden sonra yüklenenleri göremez (en az yetki, KVKK).
    /// Bölüm başkanında (advisorId null) ve açık dönemde sınır yoktur.
    /// </summary>
    private async Task<DateTime?> DocumentCutoffUtcAsync(int studentId, int? advisorId, CancellationToken cancellationToken)
    {
        if (advisorId is null)
        {
            return null;
        }
        var endDates = await db.AdvisorAssignments.AsNoTracking()
            .Where(a => a.StudentId == studentId && a.AdvisorId == advisorId)
            .Select(a => a.EndDate)
            .ToListAsync(cancellationToken);
        if (endDates.Count == 0 || endDates.Any(e => e is null))
        {
            return null;
        }
        // Bitiş günü dahil: ertesi günün başı (uygulamanın saat dilimi), belgelerin yüklenme zamanı UTC'dir
        var dayAfter = endDates.Max()!.Value.AddDays(1).ToDateTime(TimeOnly.MinValue);
        return TimeZoneInfo.ConvertTimeToUtc(dayAfter, clock.TimeZone);
    }

    private IQueryable<Document> VisibleDocuments(int studentId, DateTime? cutoffUtc) =>
        db.Documents.AsNoTracking()
            .Where(d => d.StudentId == studentId && (cutoffUtc == null || d.UploadedAt < cutoffUtc));

    /// <summary>Danışman görünümünde danışman kimliği; bölüm başkanında null (tüm notlar ve atamalar).</summary>
    private int? CurrentAdvisorId() => currentUser.IsInRole(Roles.Advisor) ? currentUser.AdvisorId : null;

    private async Task<ServiceResult<T>?> CheckAccessAsync<T>(int studentId, CancellationToken cancellationToken) =>
        await accessPolicy.CheckArchiveAccessAsync(studentId, cancellationToken) switch
        {
            StudentAccessResult.Allowed => null,
            StudentAccessResult.NotFound => ServiceResult<T>.Fail(ServiceError.NotFound, "Öğrenci bulunamadı."),
            _ => ServiceResult<T>.Fail(ServiceError.Forbidden, "Bu öğrencinin arşiv kaydını görme yetkiniz yok.")
        };
}
