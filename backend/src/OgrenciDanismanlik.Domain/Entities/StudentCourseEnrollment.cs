using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Domain.Entities;

/// <summary>
/// Öğrencinin bir dönemde aldığı ders, notu ve devamsızlığı. Kaynak: OBİS.
/// Devamsızlık ders ve dönem bazlı olduğu için ayrı tablo yerine burada tutulur.
/// </summary>
public class StudentCourseEnrollment
{
    public int Id { get; set; }
    public int StudentId { get; set; }
    public int CourseId { get; set; }
    public int TermId { get; set; }

    /// <summary>Harf notu (AA, BA, ... FF); dönem bitmeden boştur.</summary>
    public string? LetterGrade { get; set; }
    public EnrollmentStatus Status { get; set; }

    /// <summary>Dersi kaçıncı kez aldığı; 1 = ilk kez, 2 ve üzeri = tekrar.</summary>
    public int AttemptNumber { get; set; } = 1;

    /// <summary>Devamsızlık (hafta). OBİS'te tutulmuyorsa boş kalır.</summary>
    public int? AbsenceCount { get; set; }
    public int? AbsenceLimit { get; set; }

    public Student Student { get; set; } = null!;
    public Course Course { get; set; } = null!;
    public Term Term { get; set; } = null!;
}
