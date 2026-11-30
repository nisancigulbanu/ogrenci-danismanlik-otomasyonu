using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.InfoForms;

/// <summary>
/// Anne veya baba bilgileri. IsAlive zorunludur (burs puanlaması); diğerleri isteğe bağlıdır.
/// Hayatta değilse iletişim, iş ve gelir alanları kaydedilmez.
/// </summary>
public sealed record ParentInfo(
    string? FullName,
    bool? IsAlive,
    int? DeathYear,
    string? Phone,
    EducationLevel? Education,
    EmploymentStatus? Employment,
    string? Occupation,
    decimal? MonthlyIncome);

/// <summary>
/// Bilgi formunun alanları; hem kaydetme isteği hem yanıt için kullanılır.
/// Zorunlu alanlar (burs puanlamasında kullanılanlar) burada boş olabilir (nullable): eksikse sunucu alan bazında
/// Türkçe hata döner. Zorunlu: barınma, öncelikli grup ve sağlık soruları (evet/hayır), anne ve babanın hayatta olup
/// olmadığı, (ikisi de hayattaysa) birliktelikleri, hane kişi sayısı ve geliri, ailenin evi, kardeş sayıları,
/// çalışma durumu ve doğruluk beyanı.
/// </summary>
public sealed record InfoFormFields(
    // Kişisel
    DateOnly? BirthDate,
    int? BirthProvinceCode,
    Gender? Gender,
    MaritalStatus? MaritalStatus,
    BloodType? BloodType,
    string? MobilePhone,
    string? PersonalEmail,
    StudentHousing? Housing,
    string? CurrentAddress,
    string? HighSchool,
    string? ForeignLanguages,
    string? Hobbies,
    // Sağlık ve özel durumlar
    bool? HasReportedDisability,
    int? DisabilityPercentage,
    string? DisabilityDescription,
    bool? HasUnreportedHealthIssue,
    string? UnreportedHealthIssueDescription,
    bool? HasChronicCondition,
    string? ChronicConditionDescription,
    bool? IsMartyrOrVeteranRelative,
    bool? GrewUpInStateCare,
    bool? IsNationalAthlete,
    bool? IsDisasterVictim,
    // Anne-baba
    ParentInfo? Mother,
    ParentInfo? Father,
    // Aile ve ekonomik durum
    ParentsRelationship? ParentsRelationship,
    int? FamilyProvinceCode,
    string? FamilyAddress,
    int? HouseholdSize,
    decimal? HouseholdMonthlyIncome,
    FamilyHome? FamilyHome,
    int? RealEstateCount,
    int? VehicleCount,
    bool? HasDisabledOrDependentFamilyMember,
    string? DisabledOrDependentFamilyMemberDescription,
    int? SiblingCount,
    int? SiblingsInUniversity,
    int? SiblingsInHighSchool,
    int? SiblingsInPrimarySchool,
    // Öğrencinin geliri
    StudentEmployment? Employment,
    decimal? StudentMonthlyIncome,
    // Diğer
    string? OtherNotes,
    // Burslar (5.5): satırlar ayrı uçlardan eklenir/silinir; bu soru yalnızca "alıyor mu"
    bool? ReceivesScholarship);

/// <summary>Formu kaydetme isteği: alanlar + "bilgilerin doğru olduğunu beyan ederim" onayı (zorunlu).</summary>
public sealed record InfoFormRequest(InfoFormFields Fields, bool DeclarationAccepted);

/// <summary>
/// Formun görüntülenmesi. Form henüz doldurulmadıysa Fields boştur (null); burs satırları formdan bağımsız olduğu için
/// her zaman döner. İl adları ekranda kolaylık olsun diye ayrıca döner. CanEdit yalnızca öğrencinin kendisi için true'dur.
/// PhotoUploadedAt: fotoğraf varsa yüklenme zamanı (5.6); fotoğrafın kendisi ayrı, yetkili uçtan okunur.
/// </summary>
public sealed record InfoFormResponse(
    int StudentId,
    InfoFormFields? Fields,
    string? BirthProvinceName,
    string? FamilyProvinceName,
    DateTime? SubmittedAt,
    DateTime? UpdatedAt,
    bool CanEdit,
    IReadOnlyList<ScholarshipItem> Scholarships,
    DateTime? PhotoUploadedAt);

/// <summary>Burs satırı. Name: KYK için sabit ad, "Diğer" için öğrencinin yazdığı kurum adı.</summary>
public sealed record ScholarshipItem(int Id, ScholarshipType Type, string Name, decimal MonthlyAmount, bool IsRepayable);

/// <summary>Yeni burs satırı. InstitutionName ve IsRepayable yalnızca "Diğer" için (zorunlu); KYK'da yok sayılır.</summary>
public sealed record ScholarshipRequest(ScholarshipType? Type, string? InstitutionName, decimal? MonthlyAmount, bool? IsRepayable);
