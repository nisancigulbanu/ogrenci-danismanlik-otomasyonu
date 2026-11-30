using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Appointments;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Notifications;
using OgrenciDanismanlik.Application.Students;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.AdvisorAssignments;

public interface IAdvisorAssignmentService
{
    Task<ServiceResult<PagedResult<AdvisorListItem>>> ListAdvisorsAsync(AdvisorListQuery query, CancellationToken cancellationToken = default);
    Task<ServiceResult<AssignmentStudentList>> ListStudentsAsync(AssignmentStudentQuery query, CancellationToken cancellationToken = default);
    Task<ServiceResult<AssignAdvisorResult>> AssignAsync(AssignAdvisorRequest request, CancellationToken cancellationToken = default);
    Task<ServiceResult<AssignmentHistory>> GetHistoryAsync(int studentId, CancellationToken cancellationToken = default);
}

/// <summary>Danışman ataması değişen bir öğrenci ("Danışmanınız değişti" bildirimi buradan üretilir).</summary>
public sealed record AssignmentChange(int StudentId, int? PreviousAdvisorId, int NewAdvisorId);

/// <summary>
/// Danışman atama (rapor F11, Senaryo 5). Yalnızca bölüm yetkilisi, yalnızca kendi bölümünün öğrenci ve danışmanları için.
/// - Tek aktif atama: danışman değişince eski atama EndDate ile kapatılır (silinmez), yenisi açılır. Veritabanındaki
///   filtreli unique index de bunu korur.
/// - Toplu atama "hepsi ya da hiçbiri"dir: bir öğrenci bile geçersizse hiçbir değişiklik yapılmaz.
/// - Elle yapılan atama (Manual) OBİS senkronizasyonunca geri alınmaz; farklılık "OBİS ile uyuşmayan" filtresinde görünür.
/// </summary>
public class AdvisorAssignmentService(
    IApplicationDbContext db,
    IStudentAccessPolicy accessPolicy,
    ICurrentUser currentUser,
    IAuditLogger audit,
    IAppClock clock,
    INotifier notifier) : IAdvisorAssignmentService
{
    private const int MaxPageSize = 100;
    private const int MaxListedStudentNumbers = 10;

    public async Task<ServiceResult<PagedResult<AdvisorListItem>>> ListAdvisorsAsync(
        AdvisorListQuery query, CancellationToken cancellationToken = default)
    {
        if (DepartmentId() is not { } departmentId)
        {
            return Forbidden<PagedResult<AdvisorListItem>>();
        }

        var advisors = db.Advisors.AsNoTracking().Where(a => a.DepartmentId == departmentId);
        if (!query.IncludeInactive)
        {
            advisors = advisors.Where(a => a.IsActive);
        }
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            advisors = advisors.Where(a =>
                a.StaffCode.Contains(term) ||
                EF.Functions.Collate(a.FirstName + " " + a.LastName, StudentQueryService.TurkishCollation).Contains(term));
        }

        var (page, pageSize) = Paging(query.Page, query.PageSize);
        var totalCount = await advisors.CountAsync(cancellationToken);
        var items = await advisors
            .OrderBy(a => EF.Functions.Collate(a.LastName, StudentQueryService.TurkishCollation))
            .ThenBy(a => EF.Functions.Collate(a.FirstName, StudentQueryService.TurkishCollation))
            .ThenBy(a => a.StaffCode)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(a => new AdvisorListItem(
                a.Id, a.StaffCode, a.Title, a.FirstName, a.LastName, a.Email, a.IsActive,
                a.Assignments.Count(x => x.EndDate == null && x.Student.IsActive)))
            .ToListAsync(cancellationToken);

        return ServiceResult<PagedResult<AdvisorListItem>>.Ok(new PagedResult<AdvisorListItem>(items, totalCount, page, pageSize));
    }

    public async Task<ServiceResult<AssignmentStudentList>> ListStudentsAsync(
        AssignmentStudentQuery query, CancellationToken cancellationToken = default)
    {
        if (DepartmentId() is null)
        {
            return Forbidden<AssignmentStudentList>();
        }
        if (!Enum.IsDefined(query.State))
        {
            return Fail<AssignmentStudentList>(ServiceError.Validation, "Geçersiz atama durumu filtresi.");
        }

        // Bölüm yetkilisi için erişim politikası kendi bölümünün öğrencilerini döndürür
        var all = accessPolicy.VisibleStudents().AsNoTracking();
        // AdvisorAssignmentRules.IsEnrolledStatus ile aynı liste (EF sorguya çevirebilsin diye açık yazılır)
        var assignable = all.Where(s => s.IsActive && (s.Status == StudentStatus.Active || s.Status == StudentStatus.Frozen
            || s.Status == StudentStatus.Erasmus || s.Status == StudentStatus.Farabi || s.Status == StudentStatus.Mevlana
            || s.Status == StudentStatus.DisciplinarySuspension));

        var students = query.IncludeInactive ? all : assignable;
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            students = students.Where(s =>
                s.StudentNumber.Contains(term) ||
                EF.Functions.Collate(s.FirstName + " " + s.LastName, StudentQueryService.TurkishCollation).Contains(term));
        }
        if (query.ClassYear is { } classYear)
        {
            students = students.Where(s => s.ClassYear == classYear);
        }
        if (query.AdvisorId is { } advisorId)
        {
            students = students.Where(s => s.AdvisorAssignments.Any(a => a.EndDate == null && a.AdvisorId == advisorId));
        }
        students = ApplyState(students, query.State);

        var (page, pageSize) = Paging(query.Page, query.PageSize);
        var totalCount = await students.CountAsync(cancellationToken);
        var rows = await students
            .OrderBy(s => EF.Functions.Collate(s.LastName, StudentQueryService.TurkishCollation))
            .ThenBy(s => EF.Functions.Collate(s.FirstName, StudentQueryService.TurkishCollation))
            .ThenBy(s => s.StudentNumber)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(s => new
            {
                s.Id, s.StudentNumber, s.FirstName, s.LastName, s.ClassYear, s.Status, s.IsActive,
                Assignment = s.AdvisorAssignments
                    .Where(a => a.EndDate == null)
                    .Select(a => new CurrentAssignment(
                        a.Id, a.AdvisorId, a.Advisor.Title + " " + a.Advisor.FirstName + " " + a.Advisor.LastName,
                        a.Advisor.IsActive, a.StartDate, a.Source))
                    .FirstOrDefault(),
                s.ObisAdvisorId,
                ObisAdvisorName = s.ObisAdvisor == null
                    ? null
                    : s.ObisAdvisor.Title + " " + s.ObisAdvisor.FirstName + " " + s.ObisAdvisor.LastName
            })
            .ToListAsync(cancellationToken);

        var items = rows.Select(r => new AssignmentStudentItem(
                r.Id, r.StudentNumber, r.FirstName, r.LastName, r.ClassYear, r.Status, r.IsActive, r.Assignment,
                r.Assignment is not null && r.ObisAdvisorId is not null && r.ObisAdvisorId != r.Assignment.AdvisorId
                    ? r.ObisAdvisorName
                    : null,
                AdvisorAssignmentRules.IsStudentAssignable(r.IsActive, r.Status)))
            .ToList();

        var summary = new AssignmentSummary(
            await assignable.CountAsync(cancellationToken),
            await ApplyState(assignable, AssignmentState.Unassigned).CountAsync(cancellationToken),
            await ApplyState(assignable, AssignmentState.InactiveAdvisor).CountAsync(cancellationToken),
            await ApplyState(assignable, AssignmentState.ObisMismatch).CountAsync(cancellationToken));

        return ServiceResult<AssignmentStudentList>.Ok(new AssignmentStudentList(items, totalCount, page, pageSize, summary));
    }

    public async Task<ServiceResult<AssignAdvisorResult>> AssignAsync(
        AssignAdvisorRequest request, CancellationToken cancellationToken = default)
    {
        if (DepartmentId() is not { } departmentId)
        {
            return Forbidden<AssignAdvisorResult>();
        }
        if (AdvisorAssignmentRules.ValidateRequest(request) is { } error)
        {
            return Fail<AssignAdvisorResult>(ServiceError.Validation, error);
        }

        // Başka bölümün danışmanı "bulunamadı" döner; varlığı da açığa çıkmaz
        var advisor = await db.Advisors.AsNoTracking()
            .SingleOrDefaultAsync(a => a.Id == request.AdvisorId && a.DepartmentId == departmentId, cancellationToken);
        if (advisor is null)
        {
            return Fail<AssignAdvisorResult>(ServiceError.NotFound, "Danışman bulunamadı.");
        }
        if (!advisor.IsActive)
        {
            return Fail<AssignAdvisorResult>(ServiceError.Validation, "Pasif danışmana atama yapılamaz.");
        }

        var students = await accessPolicy.VisibleStudents()
            .Where(s => request.StudentIds.Contains(s.Id))
            .Select(s => new
            {
                s.Id, s.StudentNumber, s.IsActive, s.Status,
                Active = s.AdvisorAssignments.FirstOrDefault(a => a.EndDate == null)
            })
            .ToListAsync(cancellationToken);
        if (students.Count != request.StudentIds.Count)
        {
            return Fail<AssignAdvisorResult>(ServiceError.NotFound, "Seçilen öğrencilerden bazıları bulunamadı.");
        }

        var blocked = students.Where(s => !AdvisorAssignmentRules.IsStudentAssignable(s.IsActive, s.Status))
            .Select(s => s.StudentNumber).Order().ToList();
        if (blocked.Count > 0)
        {
            return Fail<AssignAdvisorResult>(ServiceError.Validation,
                $"Mezun, ilişiği kesilmiş veya OBİS'te pasif öğrencilere danışman atanamaz: {FormatNumbers(blocked)}. Hiçbir atama yapılmadı.");
        }

        var today = clock.Today;
        var note = AdvisorAssignmentRules.NormalizeNote(request.Note);
        var changes = new List<AssignmentChange>();
        var unchanged = 0;

        // Eski atamaları kapatmak ve yenilerini açmak tek transaction'dır: ya hepsi olur ya hiçbiri
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var toCreate = new List<AdvisorAssignment>();
            foreach (var student in students)
            {
                var current = student.Active;
                switch (AdvisorAssignmentRules.Decide(current?.AdvisorId, advisor.Id))
                {
                    case AssignmentDecision.Unchanged:
                        unchanged++;
                        continue;
                    case AssignmentDecision.Reassign:
                        // Sorgu izlemeli (tracking) olduğu için kayıt EF tarafından izleniyor; EndDate değişikliği kaydedilir
                        current!.EndDate = AdvisorAssignmentRules.ChangeDate(current.StartDate, today);
                        break;
                }

                toCreate.Add(new AdvisorAssignment
                {
                    StudentId = student.Id,
                    AdvisorId = advisor.Id,
                    StartDate = AdvisorAssignmentRules.ChangeDate(current?.StartDate, today),
                    Source = AssignmentSource.Manual,
                    Note = note
                });
                changes.Add(new AssignmentChange(student.Id, current?.AdvisorId, advisor.Id));
            }

            // Önce eskiler kapatılır, sonra yeniler eklenir; aksi halde "tek aktif atama" index'i ihlal edilir
            await db.SaveChangesAsync(cancellationToken);
            db.AdvisorAssignments.AddRange(toCreate);
            await db.SaveChangesAsync(cancellationToken);

            // Eski danışmanla olan başlamamış açık talepler ve onaylı randevular iptal edilir (3.1); öğrenci yeni danışmanından randevu alır
            var reassigned = changes.Where(c => c.PreviousAdvisorId is not null).Select(c => c.StudentId).ToList();
            IReadOnlyDictionary<int, int> cancelled = new Dictionary<int, int>();
            if (reassigned.Count > 0)
            {
                cancelled = await AppointmentQueries.CancelForEndedAssignmentsAsync(db, reassigned, clock.LocalNow, clock.UtcNow, cancellationToken);
            }

            // Öğrenciye "danışmanınız değişti", yeni danışmana gün içi "yeni öğrenci atandı" özeti (aynı transaction)
            await notifier.AdvisorsChangedAsync(
                changes.Select(c => new AdvisorChange(c.StudentId, c.PreviousAdvisorId, c.NewAdvisorId)).ToList(), cancelled, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Aynı anda başka bir yönetici aynı öğrenciye atama yaptıysa unique index ihlali olur
            return Fail<AssignAdvisorResult>(ServiceError.Conflict,
                "Seçilen öğrencilerden birinin ataması bu sırada başka biri tarafından değiştirildi. Listeyi yenileyip tekrar deneyin.");
        }

        return ServiceResult<AssignAdvisorResult>.Ok(new AssignAdvisorResult(changes.Count, unchanged));
    }

    public async Task<ServiceResult<AssignmentHistory>> GetHistoryAsync(int studentId, CancellationToken cancellationToken = default)
    {
        // Geçmişi bölüm yetkilisi (kendi bölümü) ve öğrencinin aktif danışmanı görür; sınır erişim politikasındadır
        if (DepartmentId() is null && !currentUser.IsInRole(Roles.Advisor))
        {
            return Forbidden<AssignmentHistory>();
        }
        switch (await accessPolicy.CheckDetailAccessAsync(studentId, cancellationToken))
        {
            case StudentAccessResult.NotFound:
                return Fail<AssignmentHistory>(ServiceError.NotFound, "Öğrenci bulunamadı.");
            case StudentAccessResult.Forbidden:
                return Fail<AssignmentHistory>(ServiceError.Forbidden, "Bu öğrencinin danışman geçmişini görme yetkiniz yok.");
        }

        var student = await db.Students.AsNoTracking()
            .Where(s => s.Id == studentId)
            .Select(s => new { s.Id, s.StudentNumber, s.FirstName, s.LastName })
            .SingleAsync(cancellationToken);

        var items = await db.AdvisorAssignments.AsNoTracking()
            .Where(a => a.StudentId == studentId)
            .OrderBy(a => a.EndDate == null ? 0 : 1)
            .ThenByDescending(a => a.StartDate)
            .ThenByDescending(a => a.Id)
            .Select(a => new AssignmentHistoryItem(
                a.Id, a.AdvisorId, a.Advisor.Title + " " + a.Advisor.FirstName + " " + a.Advisor.LastName,
                a.StartDate, a.EndDate, a.Source, a.Note, a.EndDate == null))
            .ToListAsync(cancellationToken);

        await audit.LogAsync(AuditActions.StudentViewed, currentUser.UserId, nameof(Student), studentId.ToString(),
            details: "Danışman atama geçmişi", cancellationToken: cancellationToken);

        return ServiceResult<AssignmentHistory>.Ok(new AssignmentHistory(
            student.Id, student.StudentNumber, $"{student.FirstName} {student.LastName}", items));
    }

    private static IQueryable<Student> ApplyState(IQueryable<Student> students, AssignmentState state) => state switch
    {
        AssignmentState.Unassigned => students.Where(s => !s.AdvisorAssignments.Any(a => a.EndDate == null)),
        AssignmentState.InactiveAdvisor => students.Where(s => s.AdvisorAssignments.Any(a => a.EndDate == null && !a.Advisor.IsActive)),
        AssignmentState.ObisMismatch => students.Where(s =>
            s.ObisAdvisorId != null && s.AdvisorAssignments.Any(a => a.EndDate == null && a.AdvisorId != s.ObisAdvisorId)),
        _ => students
    };

    /// <summary>Yalnızca bölümü tanımlı bölüm yetkilisi atama işlemlerine erişir.</summary>
    private int? DepartmentId() =>
        currentUser.IsInRole(Roles.DepartmentAdmin) ? currentUser.DepartmentId : null;

    private static (int Page, int PageSize) Paging(int page, int pageSize) =>
        (Math.Max(1, page), Math.Clamp(pageSize, 1, MaxPageSize));

    private static string FormatNumbers(IReadOnlyList<string> numbers) =>
        numbers.Count <= MaxListedStudentNumbers
            ? string.Join(", ", numbers)
            : $"{string.Join(", ", numbers.Take(MaxListedStudentNumbers))} ve {numbers.Count - MaxListedStudentNumbers} öğrenci daha";

    private static ServiceResult<T> Forbidden<T>() =>
        Fail<T>(ServiceError.Forbidden, "Danışman atama işlemlerini yalnızca bölüm yetkilisi yapabilir.");

    private static ServiceResult<T> Fail<T>(ServiceError error, string message) => ServiceResult<T>.Fail(error, message);
}
