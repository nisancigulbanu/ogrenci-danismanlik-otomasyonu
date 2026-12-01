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

/// <summary>
/// Öğrencinin akademik durumu. TotalEcts: kazanılmış toplam AKTS; CurrentTermEcts: bu dönem kayıtlı derslerin toplam AKTS'si
/// (ders listesi verilmez).
/// </summary>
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
    bool ExceedsNormalDuration,
    int CurrentTermEcts);

public sealed record VerifyCredentialsRequest(string? Email, string? Password);

/// <summary>Kimlik doğrulama yanıtı: yalnızca doğru/yanlış. Rol veya kişi bilgisi dönmez.</summary>
public sealed record VerifyCredentialsResponse(bool Valid);

/// <summary>Akademik takvimdeki bir dönem.</summary>
public sealed record TermResponse(string AcademicYear, TermSeason Season, DateOnly StartDate, DateOnly EndDate);

/// <summary>Öğrencinin bir dönemdeki ortalaması (DNO) ve o dönem kazandığı AKTS.</summary>
public sealed record TermResultResponse(string StudentNumber, string AcademicYear, TermSeason Season, decimal TermGpa, int EctsEarned);
