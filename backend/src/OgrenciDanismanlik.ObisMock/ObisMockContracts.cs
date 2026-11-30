using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.ObisMock;

// Sahte OBİS servisinin JSON sözleşmesi. Gerçek servisin alan adları belli olunca yalnızca uygulamadaki
// HttpObisDataSource uyarlanır. Enum'lar JSON'da metin olarak ("Active", "Erasmus") gönderilir.

/// <summary>Bölüm bilgisi. HeadStaffCode: bölüm başkanının sicil numarası (OBİS'te tanımlı değilse boş).</summary>
public sealed record DepartmentResponse(string Code, string Name, string FacultyName, string? HeadStaffCode);

public sealed record AdvisorResponse(string StaffCode, string Title, string FirstName, string LastName, string Email);

/// <summary>Öğrencinin temel bilgileri (akademik durum ayrı uçtan alınır).</summary>
public sealed record StudentResponse(string StudentNumber, string FirstName, string LastName, string Email, DateOnly EnrolledOn);

/// <summary>Danışmanın öğrencisi: temel bilgiler + danışmanlığın başladığı tarih.</summary>
public sealed record AdvisorStudentResponse(
    string StudentNumber, string FirstName, string LastName, string Email, DateOnly EnrolledOn, DateOnly AdvisorStartDate);

/// <summary>Öğrencinin akademik durumu.</summary>
public sealed record AcademicStatusResponse(
    string StudentNumber,
    string DepartmentCode,
    StudentStatus Status,
    int ClassYear,
    EducationType EducationType,
    decimal? Gpa,
    int TotalEcts,
    bool CanGraduate,
    bool HasDisciplinaryPenalty,
    bool ExceedsNormalDuration);

public sealed record VerifyCredentialsRequest(string? Email, string? Password);

/// <summary>Kimlik doğrulama yanıtı: yalnızca doğru/yanlış. Rol veya kişi bilgisi dönmez.</summary>
public sealed record VerifyCredentialsResponse(bool Valid);

// Geçici uçlar (dersler ve notlar). Ders/not bilgisi kapsam dışı olduğu için bu uçlar, ilgili ekranlar
// kaldırıldığında (yol haritası 9. adım) silinecek.

public sealed record LegacyTermResponse(string AcademicYear, TermSeason Season, DateOnly StartDate, DateOnly EndDate);

public sealed record LegacyCourseResponse(string Code, string Name, int Credit, int Ects);

public sealed record LegacyTermResultResponse(string StudentNumber, string AcademicYear, TermSeason Season, decimal TermGpa, int EctsEarned);

public sealed record LegacyEnrollmentResponse(
    string StudentNumber, string CourseCode, string AcademicYear, TermSeason Season, string? LetterGrade,
    EnrollmentStatus Status, int AttemptNumber, int? AbsenceCount, int? AbsenceLimit);
