using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Alerts;
using OgrenciDanismanlik.Application.Settings;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;
using OgrenciDanismanlik.Infrastructure.Persistence;

namespace OgrenciDanismanlik.Infrastructure.Identity;

/// <summary>
/// "DemoUsers" ayarı: örnek kayıtlar kimlere yazılsın. Kişiler yalnızca tercihtir (giriş ekranındaki hızlı giriş hesapları);
/// veri kaynağında yoklarsa uygun başka danışman ve öğrenci seçilir.
/// </summary>
public sealed class DemoOptions
{
    public const string SectionName = "DemoUsers";

    public bool Enabled { get; set; }
    public string? AdvisorEmail { get; set; }
    public string? StudentNumber { get; set; }
}

/// <summary>Örnek kaydın metnini seçmek için öğrencinin OBİS'ten gelen durumu.</summary>
internal sealed record DemoStudent(int Id, int ClassYear, decimal? Gpa, StudentStatus Status, bool IsLowGpa)
{
    public bool IsStudying => Status == StudentStatus.Active;
}

/// <summary>Örnek kayıt yazılacak danışman, aktif öğrencileri (tercih edilen önce) ve bölümünün GANO eşiği.</summary>
internal sealed record DemoAdvisor(Advisor Advisor, IReadOnlyList<DemoStudent> Students, decimal GpaThreshold);

/// <summary>Koşula uyan, daha önce seçilmemiş ilk öğrenciyi verir; uyan yoksa null (o örnek kayıt yazılmaz).</summary>
internal sealed class DemoStudentPicker(IEnumerable<DemoStudent> students)
{
    private readonly List<DemoStudent> _available = [.. students];

    public DemoStudent? Next(Func<DemoStudent, bool> fits)
    {
        var student = _available.FirstOrDefault(fits);
        if (student is not null)
        {
            _available.Remove(student);
        }
        return student;
    }
}

internal static class DemoPeople
{
    /// <summary>
    /// İki danışman: hızlı girişteki danışman (yoksa bölüm başkanı olmayan, en çok öğrencili danışman) ve bölüm başkanı.
    /// Böylece iki hesapla da girildiğinde ekranlar dolu görünür.
    /// </summary>
    public static async Task<IReadOnlyList<DemoAdvisor>> LoadAsync(AppDbContext db, DemoOptions options)
    {
        var candidates = await db.Advisors
            .Where(a => a.IsActive)
            .Select(a => new
            {
                Advisor = a,
                IsHead = db.Departments.Any(d => d.HeadAdvisorId == a.Id),
                Students = db.AdvisorAssignments.Count(x => x.AdvisorId == a.Id && x.EndDate == null && x.Student.IsActive)
            })
            .Where(a => a.Students > 0)
            .ToListAsync();

        var main = candidates
            .OrderByDescending(a => string.Equals(a.Advisor.Email, options.AdvisorEmail?.Trim(), StringComparison.OrdinalIgnoreCase))
            .ThenBy(a => a.IsHead).ThenByDescending(a => a.Students).ThenBy(a => a.Advisor.Id)
            .FirstOrDefault();
        var head = candidates.Where(a => a.IsHead && a != main).OrderBy(a => a.Advisor.Id).FirstOrDefault();

        var result = new List<DemoAdvisor>();
        foreach (var advisor in new[] { main?.Advisor, head?.Advisor }.OfType<Advisor>())
        {
            var threshold = (await db.GetDepartmentSettingsAsync(advisor.DepartmentId)).GpaThreshold;
            var students = await db.AdvisorAssignments
                .Where(a => a.AdvisorId == advisor.Id && a.EndDate == null && a.Student.IsActive)
                .OrderBy(a => a.Student.StudentNumber == options.StudentNumber ? 0 : 1).ThenBy(a => a.Student.StudentNumber)
                .Select(a => new { a.Student.Id, a.Student.ClassYear, a.Student.Gpa, a.Student.Status })
                .ToListAsync();
            result.Add(new DemoAdvisor(advisor,
                [.. students.Select(s => new DemoStudent(s.Id, s.ClassYear, s.Gpa, s.Status, AlertRules.IsLowGpa(s.Gpa, threshold)))],
                threshold));
        }
        return result;
    }

    /// <summary>Hafta sonuna denk gelen örnek tarihi önceki cumaya çeker.</summary>
    public static DateOnly PreviousWorkDay(DateOnly date) => date.DayOfWeek switch
    {
        DayOfWeek.Saturday => date.AddDays(-1),
        DayOfWeek.Sunday => date.AddDays(-2),
        _ => date
    };

    /// <summary>Hafta sonuna denk gelen örnek tarihi sonraki pazartesiye iter.</summary>
    public static DateOnly NextWorkDay(DateOnly date) => date.DayOfWeek switch
    {
        DayOfWeek.Saturday => date.AddDays(2),
        DayOfWeek.Sunday => date.AddDays(1),
        _ => date
    };
}
