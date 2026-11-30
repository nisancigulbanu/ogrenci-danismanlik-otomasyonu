using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OgrenciDanismanlik.Application.Alerts;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Curricula;
using OgrenciDanismanlik.Application.Terms;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;

namespace OgrenciDanismanlik.Application.Students;

public interface IStudentQueryService
{
    Task<ServiceResult<PagedResult<StudentListItem>>> ListAsync(StudentListQuery query, CancellationToken cancellationToken = default);
    Task<ServiceResult<StudentDetail>> GetDetailAsync(int studentId, CancellationToken cancellationToken = default);
    Task<ServiceResult<Transcript>> GetTranscriptAsync(int studentId, CancellationToken cancellationToken = default);
}

/// <summary>Öğrenci listesi, detay (OBS bilgileri) ve transkript. Tüm erişimler IStudentAccessPolicy'den geçer.</summary>
public class StudentQueryService(
    IApplicationDbContext db,
    IStudentAccessPolicy accessPolicy,
    ICurrentUser currentUser,
    IAuditLogger audit,
    ITermCalendar termCalendar,
    ICurriculumProgressCalculator curriculumProgress) : IStudentQueryService
{
    /// <summary>Türkçe harfler için (ı/I, i/İ eşleşmesi; Ç, Ş, Ü sıralaması) sorguda kullanılan karşılaştırma kuralı.</summary>
    internal const string TurkishCollation = "Turkish_CI_AS";
    private const int MaxPageSize = 100;

    public async Task<ServiceResult<PagedResult<StudentListItem>>> ListAsync(
        StudentListQuery query, CancellationToken cancellationToken = default)
    {
        if (query.GpaMin > query.GpaMax)
        {
            return Fail<PagedResult<StudentListItem>>(ServiceError.Validation, "GANO alt sınırı üst sınırdan büyük olamaz.");
        }

        // Uyarı bilgisi ("Dikkat", GANO riski) danışmana ve bölüm yetkilisine gösterilir (bölüm başkanı danışmanın gördüğünü görür)
        var includeAlerts = currentUser.IsInRole(Roles.Advisor) || currentUser.IsInRole(Roles.DepartmentAdmin);
        if (!string.IsNullOrWhiteSpace(query.Status) && !includeAlerts)
        {
            return Fail<PagedResult<StudentListItem>>(ServiceError.Forbidden,
                "Takip durumuna göre filtreleme yalnızca danışmanlar ve bölüm yetkilisi içindir.");
        }
        if (query.ObisStatus is { } obisStatusValue && !Enum.IsDefined(obisStatusValue))
        {
            return Fail<PagedResult<StudentListItem>>(ServiceError.Validation, "Geçersiz öğrenim durumu.");
        }

        // Öğrenci kendi listesinde yalnızca kendisiyle paylaşılan görüşmeleri "son görüşme" olarak görür
        var sharedNotesOnly = currentUser.IsInRole(Roles.Student);
        var students = accessPolicy.VisibleStudents().AsNoTracking();

        if (!query.IncludeInactive)
        {
            students = students.Where(s => s.IsActive);
        }
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            students = students.Where(s =>
                s.StudentNumber.Contains(term) ||
                EF.Functions.Collate(s.FirstName + " " + s.LastName, TurkishCollation).Contains(term));
        }
        if (query.ClassYear is { } classYear)
        {
            students = students.Where(s => s.ClassYear == classYear);
        }
        // Öğrenim durumu ve "mezun olabilir" OBİS'ten gelen gerçek veriye dayanır (tahmin yok); birlikte kullanılabilir
        if (query.ObisStatus is { } obisStatus)
        {
            students = students.Where(s => s.Status == obisStatus);
        }
        if (query.CanGraduate is { } canGraduate)
        {
            students = students.Where(s => s.CanGraduate == canGraduate);
        }
        if (query.GpaMin is { } gpaMin)
        {
            students = students.Where(s => s.Gpa >= gpaMin);
        }
        if (query.GpaMax is { } gpaMax)
        {
            students = students.Where(s => s.Gpa <= gpaMax);
        }

        // "Dikkat": kapanmamış uyarı veya en son görüşme notunda takip işareti (tanım tek noktada: StudentAttention)
        switch (query.Status?.Trim().ToLowerInvariant())
        {
            case null or "":
                break;
            case "attention":
                students = students.Where(StudentAttention.RequiresAttention(db));
                break;
            case "normal":
                students = students.Where(StudentAttention.NotRequiresAttention(db));
                break;
            default:
                return Fail<PagedResult<StudentListItem>>(ServiceError.Validation,
                    $"Geçersiz durum: '{query.Status}'. Kullanılabilir değerler: attention, normal.");
        }
        var defaultGpaThreshold = AlertRules.Defaults.GpaThreshold;

        IOrderedQueryable<Student>? ordered = query.Sort?.ToLowerInvariant() switch
        {
            null or "" or "name" => OrderByName(students),
            "number" => students.OrderBy(s => s.StudentNumber),
            "gpa" => students.OrderBy(s => s.Gpa).ThenBy(s => s.StudentNumber),
            "classyear" => students.OrderBy(s => s.ClassYear).ThenBy(s => s.StudentNumber),
            _ => null
        };
        if (ordered is null)
        {
            return Fail<PagedResult<StudentListItem>>(ServiceError.Validation,
                $"Geçersiz sıralama: '{query.Sort}'. Kullanılabilir değerler: name, number, gpa, classYear.");
        }

        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, MaxPageSize);
        var totalCount = await students.CountAsync(cancellationToken);

        var items = await ordered
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(s => new StudentListItem(
                s.Id,
                s.StudentNumber,
                s.FirstName,
                s.LastName,
                s.ClassYear,
                s.Status,
                s.IsActive,
                s.CanGraduate,
                s.Gpa,
                s.TotalEcts,
                s.AdvisorAssignments
                    .Where(a => a.EndDate == null)
                    .Select(a => a.Advisor.Title + " " + a.Advisor.FirstName + " " + a.Advisor.LastName)
                    .FirstOrDefault(),
                db.MeetingNotes
                    .Where(n => n.StudentId == s.Id && (!sharedNotesOnly || n.IsSharedWithStudent))
                    .Max(n => (DateOnly?)n.MeetingDate),
                null,   // RequiresAttention: aşağıda tek noktadaki ifadeyle (StudentAttention) doldurulur
                includeAlerts
                    ? s.Gpa != null && s.Gpa < (db.DepartmentAlertSettings
                        .Where(d => d.DepartmentId == s.DepartmentId)
                        .Select(d => (decimal?)d.GpaThreshold)
                        .FirstOrDefault() ?? defaultGpaThreshold)
                    : null,
                0))
            .ToListAsync(cancellationToken);

        // Mezuniyet AKTS'si öğrencinin müfredatından (müfredat seçimi tek noktada: ICurriculumResolver)
        var graduationEcts = await curriculumProgress.GetGraduationEctsAsync(items.Select(i => i.Id).ToList(), cancellationToken);
        // "Dikkat" yalnızca danışmana ve bölüm yetkilisine; sayfadaki öğrenciler için panelle aynı tanımla (StudentAttention)
        HashSet<int>? attentionIds = null;
        if (includeAlerts && items.Count > 0)
        {
            var pageIds = items.Select(i => i.Id).ToList();
            attentionIds = (await db.Students.AsNoTracking()
                .Where(s => pageIds.Contains(s.Id))
                .Where(StudentAttention.RequiresAttention(db))
                .Select(s => s.Id)
                .ToListAsync(cancellationToken)).ToHashSet();
        }
        items = items.Select(i => i with
        {
            GraduationEcts = graduationEcts[i.Id],
            RequiresAttention = attentionIds?.Contains(i.Id)
        }).ToList();

        return ServiceResult<PagedResult<StudentListItem>>.Ok(new PagedResult<StudentListItem>(items, totalCount, page, pageSize));
    }

    public async Task<ServiceResult<StudentDetail>> GetDetailAsync(int studentId, CancellationToken cancellationToken = default)
    {
        var denied = await CheckAccessAsync<StudentDetail>(studentId, cancellationToken);
        if (denied is not null)
        {
            return denied;
        }

        var student = await db.Students.AsNoTracking().Include(s => s.Department)
            .SingleAsync(s => s.Id == studentId, cancellationToken);

        var advisor = await db.AdvisorAssignments.AsNoTracking()
            .Where(a => a.StudentId == studentId && a.EndDate == null)
            .Select(a => new AdvisorSummary(a.Advisor.Id, a.Advisor.Title, a.Advisor.FirstName, a.Advisor.LastName, a.Advisor.Email))
            .SingleOrDefaultAsync(cancellationToken);

        var termResults = (await db.StudentTermResults.AsNoTracking()
                .Where(r => r.StudentId == studentId)
                .OrderBy(r => r.Term.StartDate)
                .Select(r => new { r.Term.AcademicYear, r.Term.Season, r.TermGpa, r.EctsEarned })
                .ToListAsync(cancellationToken))
            .Select(r => new TermResultItem(r.AcademicYear, r.Season, TermLabels.Format(r.AcademicYear, r.Season), r.TermGpa, r.EctsEarned))
            .ToList();

        var thresholds = await db.GetThresholdsAsync(student.DepartmentId, cancellationToken);
        var currentTerm = await termCalendar.GetCurrentTermAsync(cancellationToken);
        var currentCourses = currentTerm is null
            ? []
            : await db.StudentCourseEnrollments.AsNoTracking()
                .Where(e => e.StudentId == studentId && e.TermId == currentTerm.Id)
                .OrderBy(e => e.Course.Code)
                .Select(e => new CurrentCourseItem(e.Course.Code, e.Course.Name, e.Course.Ects, e.AttemptNumber,
                    e.AttemptNumber > 1, e.AbsenceCount, e.AbsenceLimit, e.LetterGrade,
                    AlertRules.IsAbsenceNearLimit(e.AbsenceCount, e.AbsenceLimit, thresholds.AbsenceMarginWeeks)))
                .ToListAsync(cancellationToken);

        var lastSync = await db.SyncRuns.AsNoTracking()
            .Where(r => r.Succeeded)
            .OrderByDescending(r => r.FinishedAt)
            .Select(r => (DateTime?)r.FinishedAt)
            .FirstOrDefaultAsync(cancellationToken);

        await audit.LogAsync(AuditActions.StudentViewed, currentUser.UserId, nameof(Student), studentId.ToString(),
            cancellationToken: cancellationToken);

        return ServiceResult<StudentDetail>.Ok(new StudentDetail(
            student.Id,
            student.StudentNumber,
            student.FirstName,
            student.LastName,
            student.Department.Name,
            student.Department.FacultyName,
            student.ClassYear,
            student.Status,
            student.IsActive,
            student.Email,
            student.EnrolledOn,
            student.EducationType,
            student.CanGraduate,
            student.HasDisciplinaryPenalty,
            student.ExceedsNormalDuration,
            student.Gpa,
            termResults.LastOrDefault()?.TermGpa,
            thresholds.GpaThreshold,
            student.TotalEcts,
            (await curriculumProgress.GetGraduationEctsAsync([studentId], cancellationToken))[studentId],
            currentCourses.Sum(c => c.Ects),
            currentTerm is null ? null : TermLabels.Format(currentTerm.AcademicYear, currentTerm.Season),
            termResults,
            currentCourses,
            advisor,
            lastSync));
    }

    public async Task<ServiceResult<Transcript>> GetTranscriptAsync(int studentId, CancellationToken cancellationToken = default)
    {
        var denied = await CheckAccessAsync<Transcript>(studentId, cancellationToken);
        if (denied is not null)
        {
            return denied;
        }

        var student = await db.Students.AsNoTracking().SingleAsync(s => s.Id == studentId, cancellationToken);
        var termGpas = await db.StudentTermResults.AsNoTracking()
            .Where(r => r.StudentId == studentId)
            .ToDictionaryAsync(r => r.TermId, r => r.TermGpa, cancellationToken);

        var enrollments = await db.StudentCourseEnrollments.AsNoTracking()
            .Where(e => e.StudentId == studentId)
            .Select(e => new
            {
                e.TermId, e.Term.AcademicYear, e.Term.Season, e.Term.StartDate,
                Course = new TranscriptCourse(e.Course.Code, e.Course.Name, e.Course.Credit, e.Course.Ects,
                    e.LetterGrade, e.Status, e.AttemptNumber)
            })
            .ToListAsync(cancellationToken);

        var terms = enrollments
            .GroupBy(e => new { e.TermId, e.AcademicYear, e.Season, e.StartDate })
            .OrderBy(g => g.Key.StartDate)
            .Select(g => new TranscriptTerm(
                g.Key.AcademicYear,
                g.Key.Season,
                TermLabels.Format(g.Key.AcademicYear, g.Key.Season),
                termGpas.TryGetValue(g.Key.TermId, out var gpa) ? gpa : null,
                g.Select(e => e.Course).OrderBy(c => c.Code).ToList()))
            .ToList();

        await audit.LogAsync(AuditActions.StudentViewed, currentUser.UserId, nameof(Student), studentId.ToString(),
            details: "Transkript", cancellationToken: cancellationToken);

        return ServiceResult<Transcript>.Ok(new Transcript(
            student.Id, student.StudentNumber, $"{student.FirstName} {student.LastName}", student.Gpa, terms));
    }

    private async Task<ServiceResult<T>?> CheckAccessAsync<T>(int studentId, CancellationToken cancellationToken) =>
        await accessPolicy.CheckDetailAccessAsync(studentId, cancellationToken) switch
        {
            StudentAccessResult.NotFound => Fail<T>(ServiceError.NotFound, "Öğrenci bulunamadı."),
            StudentAccessResult.Forbidden => Fail<T>(ServiceError.Forbidden, "Bu öğrencinin bilgilerini görme yetkiniz yok."),
            _ => null
        };

    private static IOrderedQueryable<Student> OrderByName(IQueryable<Student> students) =>
        students
            .OrderBy(s => EF.Functions.Collate(s.LastName, TurkishCollation))
            .ThenBy(s => EF.Functions.Collate(s.FirstName, TurkishCollation))
            .ThenBy(s => s.StudentNumber);

    private static ServiceResult<T> Fail<T>(ServiceError error, string message) => ServiceResult<T>.Fail(error, message);
}
