using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Obis;

// OBİS'ten gelen verinin taşıyıcı tipleri. Kayıtlar veritabanı Id'si yerine
// OBİS'teki doğal anahtarlarla (öğrenci no, sicil kodu, ders kodu, dönem) birbirine bağlanır.

/// <summary>OBİS'teki verinin belirli bir andaki tam kopyası.</summary>
public sealed record ObisSnapshot(
    IReadOnlyList<ObisDepartment> Departments,
    IReadOnlyList<ObisAdvisor> Advisors,
    IReadOnlyList<ObisStudent> Students,
    IReadOnlyList<ObisTerm> Terms,
    IReadOnlyList<ObisCourse> Courses,
    IReadOnlyList<ObisTermResult> TermResults,
    IReadOnlyList<ObisEnrollment> Enrollments,
    IReadOnlyList<ObisAdvisorAssignment> AdvisorAssignments);

/// <summary>Bölüm. Code: 6 haneli OBİS bölüm kodu (ör. 331100). HeadStaffCode: bölüm başkanının sicili (yoksa boş).</summary>
public sealed record ObisDepartment(string Code, string Name, string FacultyName, string? HeadStaffCode = null);

public sealed record ObisAdvisor(
    string StaffCode, string Title, string FirstName, string LastName, string DepartmentCode, string Email);

/// <summary>
/// Öğrenci: temel bilgiler + akademik durum. Son dört alan sonradan eklendiği için varsayılan değerlidir
/// (eski testler ve kaynaklar onları vermeden de derlenir).
/// </summary>
public sealed record ObisStudent(
    string StudentNumber, string FirstName, string LastName, string DepartmentCode, int ClassYear,
    StudentStatus Status, string Email, DateOnly EnrolledOn, decimal? Gpa, int TotalEcts,
    EducationType EducationType = EducationType.Day, bool CanGraduate = false,
    bool HasDisciplinaryPenalty = false, bool ExceedsNormalDuration = false);

public sealed record ObisTerm(string AcademicYear, TermSeason Season, DateOnly StartDate, DateOnly EndDate);

public sealed record ObisCourse(string Code, string Name, int Credit, int Ects);

public sealed record ObisTermResult(
    string StudentNumber, string AcademicYear, TermSeason Season, decimal TermGpa, int EctsEarned);

public sealed record ObisEnrollment(
    string StudentNumber, string CourseCode, string AcademicYear, TermSeason Season, string? LetterGrade,
    EnrollmentStatus Status, int AttemptNumber, int? AbsenceCount, int? AbsenceLimit);

/// <summary>Öğrencinin OBİS'teki güncel danışmanı.</summary>
public sealed record ObisAdvisorAssignment(string StudentNumber, string StaffCode, DateOnly StartDate);
