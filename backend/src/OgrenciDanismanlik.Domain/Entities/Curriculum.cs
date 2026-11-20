using OgrenciDanismanlik.Domain.Common;

namespace OgrenciDanismanlik.Domain.Entities;

/// <summary>
/// Bölüm müfredatı (ders planı). Bölüm yetkilisi web sitesinden girer (rapor 8.2, Bölüm 11: MufredatDersleri).
/// Şimdilik bölüm başına tek müfredat kullanılır, ama tablo ayrıdır: ileride bir bölümde eski ve yeni müfredat birlikte
/// tutulabilir ve öğrenciye/gruba müfredat ataması eklenebilir. Hangi öğrencinin hangi müfredata tabi olduğu
/// yalnızca ICurriculumResolver'da belirlenir.
/// </summary>
public class Curriculum : IAuditedEntity
{
    public int Id { get; set; }
    public int DepartmentId { get; set; }
    public required string Name { get; set; }

    /// <summary>Mezuniyet için gereken toplam AKTS.</summary>
    public int GraduationEcts { get; set; }
    public DateTime UpdatedAt { get; set; }

    public Department Department { get; set; } = null!;
    public ICollection<CurriculumCourse> Courses { get; set; } = [];
}
