using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Obis;

// OBİS'ten gelen verinin taşıyıcı tipleri. Kayıtlar veritabanı Id'si yerine
// OBİS'teki doğal anahtarlarla (öğrenci no, sicil kodu, dönem) birbirine bağlanır.
// Ders listesi, ders notları ve devamsızlık kapsam dışıdır (5.9): OBİS yalnızca toplamları (GANO, AKTS, dönem ortalaması) verir.

/// <summary>OBİS'teki verinin belirli bir andaki tam kopyası.</summary>
public sealed record ObisSnapshot(
    IReadOnlyList<ObisDepartment> Departments,
    IReadOnlyList<ObisAdvisor> Advisors,
    IReadOnlyList<ObisStudent> Students,
    IReadOnlyList<ObisTerm> Terms,
    IReadOnlyList<ObisTermResult> TermResults,
    IReadOnlyList<ObisAdvisorAssignment> AdvisorAssignments);

/// <summary>Bölüm. Code: 6 haneli OBİS bölüm kodu (ör. 331100). HeadStaffCode: bölüm başkanının sicili (yoksa boş).</summary>
public sealed record ObisDepartment(string Code, string Name, string FacultyName, string? HeadStaffCode = null);

public sealed record ObisAdvisor(
    string StaffCode, string Title, string FirstName, string LastName, string DepartmentCode, string Email);

/// <summary>
/// Öğrenci: temel bilgiler + akademik durum. TotalEcts: kazanılmış toplam AKTS; CurrentTermEcts: bu dönem kayıtlı
/// olduğu derslerin toplam AKTS'si (ders listesi alınmaz). Sondaki alanlar sonradan eklendiği için varsayılan değerlidir
/// (eski testler ve kaynaklar onları vermeden de derlenir).
/// </summary>
public sealed record ObisStudent(
    string StudentNumber, string FirstName, string LastName, string DepartmentCode, int ClassYear,
    StudentStatus Status, string Email, DateOnly EnrolledOn, decimal? Gpa, int TotalEcts,
    EducationType EducationType = EducationType.Day, bool CanGraduate = false,
    bool HasDisciplinaryPenalty = false, bool ExceedsNormalDuration = false, int CurrentTermEcts = 0);

public sealed record ObisTerm(string AcademicYear, TermSeason Season, DateOnly StartDate, DateOnly EndDate);

public sealed record ObisTermResult(
    string StudentNumber, string AcademicYear, TermSeason Season, decimal TermGpa, int EctsEarned);

/// <summary>
/// Öğrencinin OBİS'teki güncel danışmanı. EndDate doluysa öğrencinin kaydı bitmiştir (mezun, kaydı silinmiş, yatay
/// geçiş) ve bu, son danışmanıdır: senkronizasyon bu danışmanla kapalı bir dönem kaydeder ki öğrenci danışmanın
/// Arşiv'inde görünsün (Salı revizyonu, madde 2). Aktif atama açılmaz.
/// </summary>
public sealed record ObisAdvisorAssignment(string StudentNumber, string StaffCode, DateOnly StartDate, DateOnly? EndDate = null);
