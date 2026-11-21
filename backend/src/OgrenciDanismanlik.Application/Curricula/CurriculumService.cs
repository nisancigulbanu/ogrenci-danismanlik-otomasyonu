using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Alerts;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Students;
using OgrenciDanismanlik.Application.Terms;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;

namespace OgrenciDanismanlik.Application.Curricula;

public interface ICurriculumService
{
    Task<ServiceResult<CurriculumDetail>> GetAsync(CancellationToken cancellationToken = default);
    Task<ServiceResult<CurriculumDetail>> SaveAsync(CurriculumRequest request, CancellationToken cancellationToken = default);
    Task<ServiceResult<CurriculumCourseItem>> AddCourseAsync(CurriculumCourseRequest request, CancellationToken cancellationToken = default);
    Task<ServiceResult<CurriculumCourseItem>> UpdateCourseAsync(int id, CurriculumCourseUpdateRequest request, CancellationToken cancellationToken = default);
    Task<ServiceResult<bool>> RemoveCourseAsync(int id, CancellationToken cancellationToken = default);
    Task<ServiceResult<IReadOnlyList<CourseSearchItem>>> SearchCoursesAsync(string? search, CancellationToken cancellationToken = default);
}

/// <summary>
/// Bölüm müfredatının yönetimi (rapor Bölüm 4 ve 8.2): yalnızca bölüm yetkilisi, yalnızca kendi bölümü.
/// Şimdilik bölüm başına tek müfredat; hangisinin yönetildiğini ICurriculumResolver belirler.
/// Her değişiklikten sonra bölümün uyarıları (eksik ders) yeniden değerlendirilir. Değişiklikler audit log'a yazılır.
/// </summary>
public class CurriculumService(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    ICurriculumResolver resolver,
    IAlertEvaluator evaluator,
    TimeProvider time) : ICurriculumService
{
    private const string DefaultName = "Lisans Programı";
    private const int DefaultGraduationEcts = 240;
    private const int MaxSearchResults = 20;

    public async Task<ServiceResult<CurriculumDetail>> GetAsync(CancellationToken cancellationToken = default)
    {
        if (DepartmentId() is not { } departmentId)
        {
            return Forbidden<CurriculumDetail>();
        }
        var curriculumId = await resolver.GetDepartmentCurriculumIdAsync(departmentId, cancellationToken);
        return ServiceResult<CurriculumDetail>.Ok(await LoadDetailAsync(departmentId, curriculumId, cancellationToken));
    }

    public async Task<ServiceResult<CurriculumDetail>> SaveAsync(CurriculumRequest request, CancellationToken cancellationToken = default)
    {
        if (DepartmentId() is not { } departmentId)
        {
            return Forbidden<CurriculumDetail>();
        }
        if (CurriculumRules.Validate(request.Name, request.GraduationEcts) is { } error)
        {
            return Fail<CurriculumDetail>(ServiceError.Validation, error);
        }

        var curriculumId = await resolver.GetDepartmentCurriculumIdAsync(departmentId, cancellationToken);
        var curriculum = curriculumId is null
            ? null
            : await db.Curricula.SingleAsync(c => c.Id == curriculumId, cancellationToken);
        if (curriculum is null)
        {
            curriculum = new Curriculum { DepartmentId = departmentId, Name = "" };
            db.Curricula.Add(curriculum);
        }
        curriculum.Name = request.Name.Trim();
        curriculum.GraduationEcts = request.GraduationEcts;
        curriculum.UpdatedAt = time.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync(cancellationToken);

        return ServiceResult<CurriculumDetail>.Ok(await LoadDetailAsync(departmentId, curriculum.Id, cancellationToken));
    }

    public async Task<ServiceResult<CurriculumCourseItem>> AddCourseAsync(
        CurriculumCourseRequest request, CancellationToken cancellationToken = default)
    {
        if (DepartmentId() is not { } departmentId)
        {
            return Forbidden<CurriculumCourseItem>();
        }
        if (CurriculumRules.ValidateSemester(request.Semester) is { } error)
        {
            return Fail<CurriculumCourseItem>(ServiceError.Validation, error);
        }
        if (await resolver.GetDepartmentCurriculumIdAsync(departmentId, cancellationToken) is not { } curriculumId)
        {
            return Fail<CurriculumCourseItem>(ServiceError.Validation, "Önce müfredat adını ve mezuniyet AKTS'sini kaydedin.");
        }
        if (!await db.Courses.AnyAsync(c => c.Id == request.CourseId, cancellationToken))
        {
            return Fail<CurriculumCourseItem>(ServiceError.NotFound, "Ders bulunamadı.");
        }
        if (await db.CurriculumCourses.AnyAsync(cc => cc.CurriculumId == curriculumId && cc.CourseId == request.CourseId, cancellationToken))
        {
            return Fail<CurriculumCourseItem>(ServiceError.Validation, "Bu ders müfredatta zaten var.");
        }

        var entity = new CurriculumCourse
        {
            CurriculumId = curriculumId, CourseId = request.CourseId, Semester = request.Semester, IsMandatory = request.IsMandatory
        };
        db.CurriculumCourses.Add(entity);
        await TouchAndSaveAsync(curriculumId, cancellationToken);
        await evaluator.EvaluateAsync(departmentId, notify: true, cancellationToken);
        return ServiceResult<CurriculumCourseItem>.Ok(await LoadCourseAsync(entity.Id, cancellationToken));
    }

    public async Task<ServiceResult<CurriculumCourseItem>> UpdateCourseAsync(
        int id, CurriculumCourseUpdateRequest request, CancellationToken cancellationToken = default)
    {
        if (DepartmentId() is not { } departmentId)
        {
            return Forbidden<CurriculumCourseItem>();
        }
        if (CurriculumRules.ValidateSemester(request.Semester) is { } error)
        {
            return Fail<CurriculumCourseItem>(ServiceError.Validation, error);
        }
        var entity = await FindOwnCourseAsync(id, departmentId, cancellationToken);
        if (entity is null)
        {
            return Fail<CurriculumCourseItem>(ServiceError.NotFound, "Müfredat dersi bulunamadı.");
        }

        entity.Semester = request.Semester;
        entity.IsMandatory = request.IsMandatory;
        await TouchAndSaveAsync(entity.CurriculumId, cancellationToken);
        await evaluator.EvaluateAsync(departmentId, notify: true, cancellationToken);
        return ServiceResult<CurriculumCourseItem>.Ok(await LoadCourseAsync(entity.Id, cancellationToken));
    }

    public async Task<ServiceResult<bool>> RemoveCourseAsync(int id, CancellationToken cancellationToken = default)
    {
        if (DepartmentId() is not { } departmentId)
        {
            return Forbidden<bool>();
        }
        var entity = await FindOwnCourseAsync(id, departmentId, cancellationToken);
        if (entity is null)
        {
            return Fail<bool>(ServiceError.NotFound, "Müfredat dersi bulunamadı.");
        }

        db.CurriculumCourses.Remove(entity);
        await TouchAndSaveAsync(entity.CurriculumId, cancellationToken);
        await evaluator.EvaluateAsync(departmentId, notify: true, cancellationToken);
        return ServiceResult<bool>.Ok(true);
    }

    public async Task<ServiceResult<IReadOnlyList<CourseSearchItem>>> SearchCoursesAsync(
        string? search, CancellationToken cancellationToken = default)
    {
        if (DepartmentId() is not { } departmentId)
        {
            return Forbidden<IReadOnlyList<CourseSearchItem>>();
        }
        var curriculumId = await resolver.GetDepartmentCurriculumIdAsync(departmentId, cancellationToken);
        var courses = db.Courses.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            courses = courses.Where(c => c.Code.Contains(term) ||
                                         EF.Functions.Collate(c.Name, StudentQueryService.TurkishCollation).Contains(term));
        }
        var items = await courses
            .OrderBy(c => c.Code)
            .Take(MaxSearchResults)
            .Select(c => new CourseSearchItem(c.Id, c.Code, c.Name, c.Credit, c.Ects,
                db.CurriculumCourses.Any(cc => cc.CurriculumId == curriculumId && cc.CourseId == c.Id)))
            .ToListAsync(cancellationToken);
        return ServiceResult<IReadOnlyList<CourseSearchItem>>.Ok(items);
    }

    private Task<CurriculumCourse?> FindOwnCourseAsync(int id, int departmentId, CancellationToken cancellationToken) =>
        // Başka bölümün müfredat dersi "bulunamadı" döner
        db.CurriculumCourses.SingleOrDefaultAsync(cc => cc.Id == id && cc.Curriculum.DepartmentId == departmentId, cancellationToken);

    private async Task TouchAndSaveAsync(int curriculumId, CancellationToken cancellationToken)
    {
        var curriculum = await db.Curricula.SingleAsync(c => c.Id == curriculumId, cancellationToken);
        curriculum.UpdatedAt = time.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<CurriculumDetail> LoadDetailAsync(int departmentId, int? curriculumId, CancellationToken cancellationToken)
    {
        if (curriculumId is null)
        {
            var departmentName = await db.Departments.Where(d => d.Id == departmentId).Select(d => d.Name).SingleAsync(cancellationToken);
            return new CurriculumDetail(false, $"{departmentName} {DefaultName}", DefaultGraduationEcts, null, []);
        }
        var curriculum = await db.Curricula.AsNoTracking().SingleAsync(c => c.Id == curriculumId, cancellationToken);
        var courses = await db.CurriculumCourses.AsNoTracking()
            .Where(cc => cc.CurriculumId == curriculumId)
            .OrderBy(cc => cc.Semester).ThenByDescending(cc => cc.IsMandatory).ThenBy(cc => cc.Course.Code)
            .Select(cc => new CurriculumCourseItem(cc.Id, cc.CourseId, cc.Course.Code, cc.Course.Name, cc.Course.Credit, cc.Course.Ects,
                cc.Semester, cc.IsMandatory))
            .ToListAsync(cancellationToken);
        return new CurriculumDetail(true, curriculum.Name, curriculum.GraduationEcts, curriculum.UpdatedAt, courses);
    }

    private Task<CurriculumCourseItem> LoadCourseAsync(int id, CancellationToken cancellationToken) =>
        db.CurriculumCourses.AsNoTracking()
            .Where(cc => cc.Id == id)
            .Select(cc => new CurriculumCourseItem(cc.Id, cc.CourseId, cc.Course.Code, cc.Course.Name, cc.Course.Credit, cc.Course.Ects,
                cc.Semester, cc.IsMandatory))
            .SingleAsync(cancellationToken);

    private int? DepartmentId() => currentUser.IsInRole(Roles.DepartmentAdmin) ? currentUser.DepartmentId : null;

    private static ServiceResult<T> Forbidden<T>() =>
        Fail<T>(ServiceError.Forbidden, "Müfredatı yalnızca bölüm yetkilisi yönetebilir.");

    private static ServiceResult<T> Fail<T>(ServiceError error, string message) => ServiceResult<T>.Fail(error, message);
}

public interface IStudentCurriculumService
{
    Task<ServiceResult<CurriculumProgress>> GetProgressAsync(int studentId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Öğrencinin müfredata göre eksik zorunlu dersleri (rapor F8). Erişim: aktif danışman ve öğrencinin kendisi
/// (IStudentAccessPolicy). Bölüm yetkilisi akademik ayrıntı görmez.
/// </summary>
public class StudentCurriculumService(
    IStudentAccessPolicy accessPolicy,
    ICurriculumProgressCalculator calculator,
    ITermCalendar termCalendar,
    ICurrentUser currentUser,
    IAuditLogger audit) : IStudentCurriculumService
{
    public async Task<ServiceResult<CurriculumProgress>> GetProgressAsync(int studentId, CancellationToken cancellationToken = default)
    {
        switch (await accessPolicy.CheckDetailAccessAsync(studentId, cancellationToken))
        {
            case StudentAccessResult.NotFound:
                return ServiceResult<CurriculumProgress>.Fail(ServiceError.NotFound, "Öğrenci bulunamadı.");
            case StudentAccessResult.Forbidden:
                return ServiceResult<CurriculumProgress>.Fail(ServiceError.Forbidden, "Bu öğrencinin bilgilerini görme yetkiniz yok.");
        }

        var term = await termCalendar.GetCurrentTermAsync(cancellationToken);
        var progress = (await calculator.CalculateAsync([studentId], term, cancellationToken))[studentId];

        await audit.LogAsync(AuditActions.StudentViewed, currentUser.UserId, nameof(Student), studentId.ToString(),
            details: "Müfredat durumu", cancellationToken: cancellationToken);
        return ServiceResult<CurriculumProgress>.Ok(progress);
    }
}
