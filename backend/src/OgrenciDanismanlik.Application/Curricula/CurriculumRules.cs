using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Curricula;

/// <summary>Eksik zorunlu dersin durumu.</summary>
public enum MissingCourseStatus
{
    /// <summary>Hiç almamış.</summary>
    NotTaken,

    /// <summary>Almış ama geçememiş (kalmış veya bırakmış), bu dönem de almıyor.</summary>
    Failed,

    /// <summary>Bu dönem alıyor (sonuç henüz yok).</summary>
    EnrolledNow
}

/// <summary>Karşılaştırma için müfredat dersi (ders bilgisi OBİS kataloğundan).</summary>
public sealed record CurriculumCourseInfo(string Code, string Name, int Ects, int Semester, bool IsMandatory);

/// <summary>Öğrencinin bir ders kaydı (OBİS).</summary>
public sealed record StudentCourseRecord(string Code, int TermId, EnrollmentStatus Status);

/// <summary>
/// Mezuniyet için eksik zorunlu ders. IsOverdue: planlandığı yarıyıl öğrencinin bulunduğu yarıyıldan önce.
/// IsOfferedThisTerm: ders bu dönem açılmış (IOfferedCourses).
/// </summary>
public sealed record MissingCourse(
    string Code, string Name, int Ects, int Semester, MissingCourseStatus Status, bool IsOverdue, bool IsOfferedThisTerm);

/// <summary>
/// Müfredat ve eksik ders kuralları (rapor F8). Veritabanına bağımlı değildir; birim testiyle sınanır.
/// Eksik ders karşılaştırması yalnızca burada, ders koduna göre yapılır: ileride eşdeğer (intibak) dersler
/// eklendiğinde kodlar karşılaştırmadan önce burada eşlenecek.
/// </summary>
public static class CurriculumRules
{
    public const int NameMaxLength = 200;
    public const int MaxGraduationEcts = 400;
    public const int MaxSemester = 12;

    /// <summary>
    /// Öğrencinin bulunduğu yarıyıl (OBİS'teki sınıf ve güncel dönemden): güz 2×sınıf−1, bahar ve yaz 2×sınıf.
    /// Yalnızca "ders geride kaldı mı" sorusu için kullanılır.
    /// </summary>
    public static int CurrentSemester(int classYear, TermSeason season) =>
        season == TermSeason.Fall ? 2 * classYear - 1 : 2 * classYear;

    /// <summary>
    /// Yaz dönemi isteğe bağlı olduğu için eksik ders uyarısı yalnızca güz ve bahar dönemlerinde değerlendirilir.
    /// Yazın bu türün uyarıları ne açılır ne kapanır; güz başında yeniden değerlendirilir.
    /// </summary>
    public static bool EvaluatesMissingCourses(TermSeason season) => season != TermSeason.Summer;

    /// <summary>
    /// Müfredattaki zorunlu derslerden öğrencinin geçmediklerini bulur (tek karşılaştırma noktası).
    /// Bir dersten herhangi bir kayıtta "Passed" ise ders geçilmiştir (sonradan tekrar alınıp geçilen dahil).
    /// Seçmeli dersler F8 gereği hesaba katılmaz.
    /// </summary>
    public static IReadOnlyList<MissingCourse> FindMissingMandatory(
        IEnumerable<CurriculumCourseInfo> curriculum,
        IEnumerable<StudentCourseRecord> records,
        int? currentTermId,
        int currentSemester,
        IReadOnlySet<string> offeredCodes)
    {
        var byCode = records
            .GroupBy(r => r.Code, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        return curriculum
            .Where(c => c.IsMandatory)
            .Select(c => (Course: c, Records: byCode.GetValueOrDefault(c.Code) ?? []))
            .Where(x => !x.Records.Any(r => r.Status == EnrollmentStatus.Passed))
            .Select(x => new MissingCourse(
                x.Course.Code,
                x.Course.Name,
                x.Course.Ects,
                x.Course.Semester,
                StatusOf(x.Records, currentTermId),
                x.Course.Semester < currentSemester,
                offeredCodes.Contains(x.Course.Code)))
            .OrderBy(m => m.Semester).ThenBy(m => m.Code, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>Uyarı için sayılan dersler: geride kalmış, bu dönem açılmış ve öğrencinin bu dönem almadığı zorunlu dersler.</summary>
    public static int CountForAlert(IEnumerable<MissingCourse> missing) =>
        missing.Count(m => m.IsOverdue && m.IsOfferedThisTerm && m.Status != MissingCourseStatus.EnrolledNow);

    /// <summary>Müfredat adı ve mezuniyet AKTS'sini doğrular.</summary>
    public static string? Validate(string? name, int graduationEcts)
    {
        var trimmed = name?.Trim() ?? "";
        if (trimmed.Length == 0)
        {
            return "Müfredat adı boş olamaz.";
        }
        if (trimmed.Length > NameMaxLength)
        {
            return $"Müfredat adı en fazla {NameMaxLength} karakter olabilir.";
        }
        if (graduationEcts is < 1 or > MaxGraduationEcts)
        {
            return $"Mezuniyet AKTS'si 1 ile {MaxGraduationEcts} arasında olmalıdır.";
        }
        return null;
    }

    public static string? ValidateSemester(int semester) =>
        semester is < 1 or > MaxSemester ? $"Yarıyıl 1 ile {MaxSemester} arasında olmalıdır." : null;

    private static MissingCourseStatus StatusOf(List<StudentCourseRecord> records, int? currentTermId)
    {
        if (currentTermId is { } termId && records.Any(r => r.TermId == termId && r.Status == EnrollmentStatus.Enrolled))
        {
            return MissingCourseStatus.EnrolledNow;
        }
        return records.Count > 0 ? MissingCourseStatus.Failed : MissingCourseStatus.NotTaken;
    }
}
