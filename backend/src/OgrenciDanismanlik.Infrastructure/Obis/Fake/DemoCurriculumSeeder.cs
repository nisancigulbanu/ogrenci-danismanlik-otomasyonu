using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Infrastructure.Persistence;

namespace OgrenciDanismanlik.Infrastructure.Obis.Fake;

/// <summary>
/// YALNIZCA GELİŞTİRME İÇİN: sahte bölümün müfredatı yoksa örnek ders planından (FakeCurriculum) yükler.
/// Gerçek kullanımda müfredatı bölüm yetkilisi ekrandan girer. Kodu "BMS" ile başlayan dersler seçmelidir.
/// </summary>
internal static class DemoCurriculumSeeder
{
    public static async Task<int> SeedAsync(AppDbContext db, TimeProvider time)
    {
        var department = await db.Departments.SingleOrDefaultAsync(d => d.Code == FakeObisDataSource.DepartmentCode);
        if (department is null || await db.Curricula.AnyAsync(c => c.DepartmentId == department.Id))
        {
            return 0;
        }

        var courseIds = await db.Courses.ToDictionaryAsync(c => c.Code, c => c.Id);
        var curriculum = new Curriculum
        {
            DepartmentId = department.Id,
            Name = $"{department.Name} Lisans Programı",
            GraduationEcts = 240,
            UpdatedAt = time.GetUtcNow().UtcDateTime
        };
        foreach (var course in FakeCurriculum.Courses.Where(c => courseIds.ContainsKey(c.Code)))
        {
            curriculum.Courses.Add(new CurriculumCourse
            {
                CourseId = courseIds[course.Code],
                Semester = course.Semester,
                IsMandatory = !course.Code.StartsWith("BMS", StringComparison.Ordinal)
            });
        }
        db.Curricula.Add(curriculum);
        await db.SaveChangesAsync();
        return curriculum.Courses.Count;
    }
}
