using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Students;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.AdvisorAssignments;

public interface IAdvisorAssignmentService
{
    Task<ServiceResult<PagedResult<AdvisorListItem>>> ListAdvisorsAsync(AdvisorListQuery query, CancellationToken cancellationToken = default);
    Task<ServiceResult<AssignmentStudentList>> ListStudentsAsync(AssignmentStudentQuery query, CancellationToken cancellationToken = default);
    Task<ServiceResult<AssignmentHistory>> GetHistoryAsync(int studentId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Danışman atamaları, salt okunur (6.2). Atamalar yalnızca OBİS'ten gelir (ObisSyncService); bu uygulamada hiçbir rol
/// atama yapamaz ya da değiştiremez. Bölüm yetkilisi kendi bölümünün öğrencilerini, danışmanlarını ve atama geçmişini görür.
/// Tek aktif atama kuralı senkronizasyonda uygulanır; veritabanındaki filtreli unique index de bunu korur.
/// </summary>
public class AdvisorAssignmentService(
    IApplicationDbContext db,
    IStudentAccessPolicy accessPolicy,
    ICurrentUser currentUser,
    IAuditLogger audit) : IAdvisorAssignmentService
{
    private const int MaxPageSize = 100;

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
        // Bölümle kaydı süren öğrenciler: AdvisorAssignmentRules.IsEnrolledStatus ile aynı liste (EF sorguya çevirebilsin diye açık yazılır)
        var enrolled = all.Where(s => s.IsActive && (s.Status == StudentStatus.Active || s.Status == StudentStatus.Frozen
            || s.Status == StudentStatus.Erasmus || s.Status == StudentStatus.Farabi || s.Status == StudentStatus.Mevlana
            || s.Status == StudentStatus.DisciplinarySuspension));

        var students = query.IncludeInactive ? all : enrolled;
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
                    .FirstOrDefault()
            })
            .ToListAsync(cancellationToken);

        var items = rows.Select(r => new AssignmentStudentItem(
                r.Id, r.StudentNumber, r.FirstName, r.LastName, r.ClassYear, r.Status, r.IsActive, r.Assignment))
            .ToList();

        var summary = new AssignmentSummary(
            await enrolled.CountAsync(cancellationToken),
            await ApplyState(enrolled, AssignmentState.Unassigned).CountAsync(cancellationToken),
            await ApplyState(enrolled, AssignmentState.InactiveAdvisor).CountAsync(cancellationToken));

        return ServiceResult<AssignmentStudentList>.Ok(new AssignmentStudentList(items, totalCount, page, pageSize, summary));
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
        _ => students
    };

    /// <summary>Atama listelerini yalnızca bölümü tanımlı bölüm yetkilisi görür.</summary>
    private int? DepartmentId() =>
        currentUser.IsInRole(Roles.DepartmentAdmin) ? currentUser.DepartmentId : null;

    private static (int Page, int PageSize) Paging(int page, int pageSize) =>
        (Math.Max(1, page), Math.Clamp(pageSize, 1, MaxPageSize));

    private static ServiceResult<T> Forbidden<T>() =>
        Fail<T>(ServiceError.Forbidden, "Danışman atamalarını yalnızca bölüm yetkilisi görebilir.");

    private static ServiceResult<T> Fail<T>(ServiceError error, string message) => ServiceResult<T>.Fail(error, message);
}
