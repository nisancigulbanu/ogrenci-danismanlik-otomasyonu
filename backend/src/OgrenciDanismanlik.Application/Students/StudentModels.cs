using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Students;

/// <summary>Öğrenci listesi sorgu parametreleri (query string).</summary>
public class StudentListQuery
{
    /// <summary>Ad, soyad veya öğrenci no içinde arar (Türkçe büyük/küçük harf duyarsız).</summary>
    public string? Search { get; set; }
    public int? ClassYear { get; set; }
    public decimal? GpaMin { get; set; }
    public decimal? GpaMax { get; set; }

    /// <summary>
    /// Takip durumu: attention = uyarısı veya takip işareti olanlar; normal = olmayanlar (danışman ve bölüm yetkilisi).
    /// OBİS'teki öğrenim durumundan ayrıdır (bkz. ObisStatus).
    /// </summary>
    public string? Status { get; set; }

    /// <summary>OBİS'teki öğrenim durumu (Active, Frozen, Erasmus ...).</summary>
    public StudentStatus? ObisStatus { get; set; }

    /// <summary>OBİS'e göre "mezun olabilir" işareti; durumdan bağımsızdır, durum filtresiyle birlikte kullanılabilir.</summary>
    public bool? CanGraduate { get; set; }

    /// <summary>Mezun / ilişiği kesilmiş (OBİS'te pasif) öğrencileri de getirir.</summary>
    public bool IncludeInactive { get; set; }

    /// <summary>name (varsayılan), number, gpa, classYear</summary>
    public string? Sort { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

/// <summary>
/// Liste satırı. Bölüm yetkilisi danışmanla aynı bilgileri görür.
/// LastMeetingDate: en son görüşme notunun tarihi (öğrenci için yalnızca paylaşılan notlardan); sorguda hesaplanır, saklanmaz.
/// RequiresAttention ("Dikkat"): kapanmamış uyarı veya en son notta takip işareti var. GpaAtRisk: GANO bölüm eşiğinin altında.
/// Bu ikisi danışmana ve bölüm yetkilisine döner; öğrenci için boştur.
/// GraduationEcts: öğrencinin müfredatına göre mezuniyet AKTS'si ("x / 240").
/// </summary>
public sealed record StudentListItem(
    int Id,
    string StudentNumber,
    string FirstName,
    string LastName,
    int ClassYear,
    StudentStatus Status,
    bool IsActive,
    bool CanGraduate,
    decimal? Gpa,
    int? TotalEcts,
    string? AdvisorName,
    DateOnly? LastMeetingDate,
    bool? RequiresAttention,
    bool? GpaAtRisk,
    int GraduationEcts);

public sealed record AdvisorSummary(int Id, string Title, string FirstName, string LastName, string Email);

public sealed record TermResultItem(string AcademicYear, TermSeason Season, string Label, decimal TermGpa, int EctsEarned);

public sealed record CurrentCourseItem(
    string Code,
    string Name,
    int Ects,
    int AttemptNumber,
    bool IsRepeat,
    int? AbsenceCount,
    int? AbsenceLimit,
    string? LetterGrade,
    bool AbsenceNearLimit);

/// <summary>Öğrenci detay ekranının OBS (salt okunur) kısmı.</summary>
public sealed record StudentDetail(
    int Id,
    string StudentNumber,
    string FirstName,
    string LastName,
    string DepartmentName,
    string FacultyName,
    int ClassYear,
    StudentStatus Status,
    bool IsActive,
    string Email,
    DateOnly EnrolledOn,
    EducationType EducationType,
    bool CanGraduate,
    bool HasDisciplinaryPenalty,
    bool ExceedsNormalDuration,
    decimal? Gpa,
    decimal? LastTermGpa,
    decimal GpaRiskThreshold,
    int TotalEcts,
    int GraduationEcts,
    int CurrentTermEcts,
    string? CurrentTermLabel,
    IReadOnlyList<TermResultItem> TermResults,
    IReadOnlyList<CurrentCourseItem> CurrentCourses,
    AdvisorSummary? Advisor,
    DateTime? ObisLastSyncedAt);

public sealed record TranscriptCourse(
    string Code, string Name, int Credit, int Ects, string? LetterGrade, EnrollmentStatus Status, int AttemptNumber);

public sealed record TranscriptTerm(string AcademicYear, TermSeason Season, string Label, decimal? TermGpa, IReadOnlyList<TranscriptCourse> Courses);

public sealed record Transcript(int StudentId, string StudentNumber, string FullName, decimal? Gpa, IReadOnlyList<TranscriptTerm> Terms);
