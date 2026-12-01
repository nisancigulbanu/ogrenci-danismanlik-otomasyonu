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

    // ---- 5.8: danışman, bilgi formu, burs ve puan filtreleri (yalnızca danışman ve bölüm yetkilisi) ----

    /// <summary>Aktif danışmanı bu olan öğrenciler (bölüm başkanı için; danışman zaten yalnızca kendi öğrencilerini görür).</summary>
    public int? AdvisorId { get; set; }

    /// <summary>Bilgi formunu doldurmuş (true) / doldurmamış (false).</summary>
    public bool? FormFilled { get; set; }

    /// <summary>Şehit/gazi yakını olanlar.</summary>
    public bool? MartyrOrVeteranRelative { get; set; }

    /// <summary>Doğum yeri il plaka kodu (1–81).</summary>
    public int? BirthProvinceCode { get; set; }

    /// <summary>Ailenin yaşadığı il plaka kodu (1–81).</summary>
    public int? FamilyProvinceCode { get; set; }

    /// <summary>Resmi (raporlu) engeli olanlar.</summary>
    public bool? ReportedDisability { get; set; }

    /// <summary>Gayriresmi engel: raporu olmayan sağlık sorunu olanlar.</summary>
    public bool? UnreportedHealthIssue { get; set; }

    public BloodType? BloodType { get; set; }

    /// <summary>
    /// Burs: any = en az bir burs/kredi satırı olanlar; none = formu doldurmuş ve hiç satırı olmayanlar
    /// (formu doldurmamış öğrencinin burs durumu bilinmez); kyk = KYK bursu ya da KYK kredisi alanlar.
    /// </summary>
    public string? Scholarship { get; set; }

    /// <summary>Burs puanı bu değer ve üstünde olanlar (puan hesaplanamayanlar dahil edilmez).</summary>
    public int? ScoreMin { get; set; }

    /// <summary>Yemek bursu ihtiyacı olanlar (true) / olmayanlar (false); puanı hesaplanamayanlar dahil edilmez.</summary>
    public bool? NeedsMealScholarship { get; set; }

    /// <summary>Bilgi formu ya da burs puanına dayanan bir filtre seçili mi? (Bu filtreler yalnızca danışman ve bölüm yetkilisi içindir.)</summary>
    public bool HasCounselingFilters =>
        AdvisorId is not null || FormFilled is not null || MartyrOrVeteranRelative is not null || BirthProvinceCode is not null
        || FamilyProvinceCode is not null || ReportedDisability is not null || UnreportedHealthIssue is not null || BloodType is not null
        || !string.IsNullOrWhiteSpace(Scholarship) || ScoreMin is not null || NeedsMealScholarship is not null;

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
/// FormFilled, ScholarshipScore, NeedsMealScholarship (5.8): danışman ve bölüm yetkilisi için; öğrenciye boş döner.
/// ScholarshipScore yalnızca hesaplanabiliyorsa (form dolu, net asgari ücret girilmiş) doludur.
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
    int GraduationEcts,
    bool? FormFilled = null,
    int? ScholarshipScore = null,
    bool? NeedsMealScholarship = null);

/// <summary>
/// Excel satırı (5.8, kullanıcı kararı: liste + filtre alanları). Telefon, adres ve sağlık açıklamaları bilinçli olarak
/// YOKTUR (KVKK: dosya cihazdan çıkar). Formu doldurmamış öğrencide form alanları boştur.
/// </summary>
public sealed record StudentExportRow(
    string StudentNumber,
    string FullName,
    int ClassYear,
    StudentStatus Status,
    bool CanGraduate,
    decimal? Gpa,
    int TotalEcts,
    string? AdvisorName,
    bool RequiresAttention,
    DateOnly? LastMeetingDate,
    bool FormFilled,
    string? BirthProvince,
    string? FamilyProvince,
    BloodType? BloodType,
    bool? MartyrOrVeteranRelative,
    bool? ReportedDisability,
    int? DisabilityPercentage,
    bool? UnreportedHealthIssue,
    string Scholarships,
    int? ScholarshipScore,
    bool? NeedsMealScholarship);

/// <summary>Excel dosyasını üretir (uygulaması Infrastructure'da, ClosedXML).</summary>
public interface IStudentListExcelWriter
{
    byte[] Write(IReadOnlyList<StudentExportRow> rows, DateTime generatedAtLocal);
}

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
