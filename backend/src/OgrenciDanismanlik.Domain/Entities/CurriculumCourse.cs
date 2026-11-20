using OgrenciDanismanlik.Domain.Common;

namespace OgrenciDanismanlik.Domain.Entities;

/// <summary>Müfredattaki bir ders: OBİS ders kataloğundan seçilir; planlandığı yarıyıl ve zorunlu/seçmeli bilgisiyle.</summary>
public class CurriculumCourse : IAuditedEntity
{
    public int Id { get; set; }
    public int CurriculumId { get; set; }
    public int CourseId { get; set; }

    /// <summary>Planlandığı yarıyıl (1 = 1. sınıf güz).</summary>
    public int Semester { get; set; }
    public bool IsMandatory { get; set; }

    public Curriculum Curriculum { get; set; } = null!;
    public Course Course { get; set; } = null!;
}
