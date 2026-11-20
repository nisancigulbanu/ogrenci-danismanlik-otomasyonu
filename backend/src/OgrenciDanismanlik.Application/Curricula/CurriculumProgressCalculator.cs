using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Domain.Entities;

namespace OgrenciDanismanlik.Application.Curricula;

/// <summary>
/// Öğrencinin hangi müfredata tabi olduğunu belirleyen TEK nokta.
/// Şimdilik: öğrencinin bölümünün müfredatı (bölüm başına tek müfredat). Giriş yılı gibi sabit bir kuralla hesaplanmaz;
/// ileride öğrenciye/gruba müfredat ataması (kaynağı OBİS veya elle) eklendiğinde yalnızca bu sınıf değişir.
/// </summary>
public interface ICurriculumResolver
{
    /// <summary>Öğrenci Id → müfredat Id. Müfredatı olmayan öğrenci sözlükte yer almaz.</summary>
    Task<IReadOnlyDictionary<int, int>> ResolveAsync(IReadOnlyCollection<int> studentIds, CancellationToken cancellationToken = default);

    /// <summary>Bölüm yetkilisinin yönettiği müfredat (şimdilik bölümün tek müfredatı).</summary>
    Task<int?> GetDepartmentCurriculumIdAsync(int departmentId, CancellationToken cancellationToken = default);
}

public class DepartmentCurriculumResolver(IApplicationDbContext db) : ICurriculumResolver
{
    public async Task<IReadOnlyDictionary<int, int>> ResolveAsync(
        IReadOnlyCollection<int> studentIds, CancellationToken cancellationToken = default)
    {
        var byDepartment = await db.Curricula.AsNoTracking()
            .GroupBy(c => c.DepartmentId)
            .Select(g => new { DepartmentId = g.Key, CurriculumId = g.Min(c => c.Id) })
            .ToDictionaryAsync(x => x.DepartmentId, x => x.CurriculumId, cancellationToken);
        if (byDepartment.Count == 0)
        {
            return new Dictionary<int, int>();
        }

        var students = await db.Students.AsNoTracking()
            .Where(s => studentIds.Contains(s.Id))
            .Select(s => new { s.Id, s.DepartmentId })
            .ToListAsync(cancellationToken);
        return students
            .Where(s => byDepartment.ContainsKey(s.DepartmentId))
            .ToDictionary(s => s.Id, s => byDepartment[s.DepartmentId]);
    }

    public Task<int?> GetDepartmentCurriculumIdAsync(int departmentId, CancellationToken cancellationToken = default) =>
        db.Curricula.AsNoTracking()
            .Where(c => c.DepartmentId == departmentId)
            .OrderBy(c => c.Id)
            .Select(c => (int?)c.Id)
            .FirstOrDefaultAsync(cancellationToken);
}

/// <summary>
/// "Bu dönem açılan dersler" için TEK nokta. Şimdilik: dönemde en az bir öğrenci kaydı olan dersler (OBİS ders kayıtları).
/// Böylece dönem başında, kayıtlar yapılmadan önce hiçbir ders açık sayılmaz ve yanlış uyarı çıkmaz.
/// İleride OBİS açılan dersler listesini verirse yalnızca bu sınıf değişir.
/// </summary>
public interface IOfferedCourses
{
    Task<IReadOnlySet<string>> GetOfferedCourseCodesAsync(int termId, CancellationToken cancellationToken = default);
}

public class EnrollmentBasedOfferedCourses(IApplicationDbContext db) : IOfferedCourses
{
    public async Task<IReadOnlySet<string>> GetOfferedCourseCodesAsync(int termId, CancellationToken cancellationToken = default) =>
        (await db.StudentCourseEnrollments.AsNoTracking()
            .Where(e => e.TermId == termId)
            .Select(e => e.Course.Code)
            .Distinct()
            .ToListAsync(cancellationToken))
        .ToHashSet(StringComparer.OrdinalIgnoreCase);
}

/// <summary>Öğrencilerin müfredata göre durumunu hesaplar (yetki kontrolü yapmaz; çağıran servis yapar).</summary>
public interface ICurriculumProgressCalculator
{
    Task<IReadOnlyDictionary<int, CurriculumProgress>> CalculateAsync(
        IReadOnlyCollection<int> studentIds, Term? currentTerm, CancellationToken cancellationToken = default);

    /// <summary>Öğrenci Id → mezuniyet AKTS'si (müfredatı yoksa ayardaki varsayılan).</summary>
    Task<IReadOnlyDictionary<int, int>> GetGraduationEctsAsync(IReadOnlyCollection<int> studentIds, CancellationToken cancellationToken = default);
}

public class CurriculumProgressCalculator(
    IApplicationDbContext db,
    ICurriculumResolver resolver,
    IOfferedCourses offeredCourses,
    IOptions<AcademicOptions> academicOptions) : ICurriculumProgressCalculator
{
    public async Task<IReadOnlyDictionary<int, CurriculumProgress>> CalculateAsync(
        IReadOnlyCollection<int> studentIds, Term? currentTerm, CancellationToken cancellationToken = default)
    {
        var students = await db.Students.AsNoTracking()
            .Where(s => studentIds.Contains(s.Id))
            .Select(s => new { s.Id, s.ClassYear, s.TotalEcts })
            .ToListAsync(cancellationToken);
        var curriculumByStudent = await resolver.ResolveAsync(studentIds, cancellationToken);
        var curricula = await LoadCurriculaAsync(curriculumByStudent.Values.Distinct().ToList(), cancellationToken);

        var records = (await db.StudentCourseEnrollments.AsNoTracking()
                .Where(e => studentIds.Contains(e.StudentId))
                .Select(e => new { e.StudentId, e.Course.Code, e.TermId, e.Status })
                .ToListAsync(cancellationToken))
            .ToLookup(r => r.StudentId, r => new StudentCourseRecord(r.Code, r.TermId, r.Status));

        var offered = currentTerm is null
            ? new HashSet<string>()
            : await offeredCourses.GetOfferedCourseCodesAsync(currentTerm.Id, cancellationToken);

        var result = new Dictionary<int, CurriculumProgress>();
        foreach (var student in students)
        {
            var semester = currentTerm is null
                ? 2 * student.ClassYear
                : CurriculumRules.CurrentSemester(student.ClassYear, currentTerm.Season);

            if (!curriculumByStudent.TryGetValue(student.Id, out var curriculumId))
            {
                result[student.Id] = new CurriculumProgress(false, null, academicOptions.Value.GraduationEcts, student.TotalEcts, 0, 0, semester, []);
                continue;
            }

            var curriculum = curricula[curriculumId];
            var missing = CurriculumRules.FindMissingMandatory(curriculum.Courses, records[student.Id], currentTerm?.Id, semester, offered);
            var mandatoryCount = curriculum.Courses.Count(c => c.IsMandatory);
            result[student.Id] = new CurriculumProgress(
                true, curriculum.Name, curriculum.GraduationEcts, student.TotalEcts, mandatoryCount, mandatoryCount - missing.Count, semester, missing);
        }
        return result;
    }

    public async Task<IReadOnlyDictionary<int, int>> GetGraduationEctsAsync(
        IReadOnlyCollection<int> studentIds, CancellationToken cancellationToken = default)
    {
        var curriculumByStudent = await resolver.ResolveAsync(studentIds, cancellationToken);
        var curriculumIds = curriculumByStudent.Values.Distinct().ToList();
        var ects = await db.Curricula.AsNoTracking()
            .Where(c => curriculumIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.GraduationEcts, cancellationToken);
        return studentIds.Distinct().ToDictionary(
            id => id,
            id => curriculumByStudent.TryGetValue(id, out var cid) ? ects[cid] : academicOptions.Value.GraduationEcts);
    }

    private async Task<Dictionary<int, (string Name, int GraduationEcts, List<CurriculumCourseInfo> Courses)>> LoadCurriculaAsync(
        List<int> curriculumIds, CancellationToken cancellationToken)
    {
        var courses = (await db.CurriculumCourses.AsNoTracking()
                .Where(cc => curriculumIds.Contains(cc.CurriculumId))
                .Select(cc => new { cc.CurriculumId, cc.Course.Code, cc.Course.Name, cc.Course.Ects, cc.Semester, cc.IsMandatory })
                .ToListAsync(cancellationToken))
            .ToLookup(c => c.CurriculumId, c => new CurriculumCourseInfo(c.Code, c.Name, c.Ects, c.Semester, c.IsMandatory));

        return await db.Curricula.AsNoTracking()
            .Where(c => curriculumIds.Contains(c.Id))
            .Select(c => new { c.Id, c.Name, c.GraduationEcts })
            .ToDictionaryAsync(c => c.Id, c => (c.Name, c.GraduationEcts, courses[c.Id].ToList()), cancellationToken);
    }
}
