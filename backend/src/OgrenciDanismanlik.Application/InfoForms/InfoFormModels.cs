using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.InfoForms;

/// <summary>
/// Anne veya baba bilgileri (fakülte formundaki satırlar). IsAlive zorunludur (burs puanlaması); diğerleri isteğe bağlıdır.
/// Hayatta değilse iletişim, iş ve gelir alanları kaydedilmez.
/// </summary>
public sealed record ParentInfo(
    string? FullName,
    string? Phone,
    string? Occupation,
    bool? HasSocialSecurity,
    string? Workplace,
    decimal? MonthlyIncome,
    EducationLevel? Education,
    bool? IsAlive,
    int? DeathYear);

/// <summary>
/// Bilgi formunun alanları; hem kaydetme isteği hem yanıt için kullanılır. Sıra, fakültenin basılı formuyla (TF-ÖİŞL-13)
/// aynıdır; ardından burs değerlendirmesi için ek alanlar gelir.
/// Zorunlu alanlar (burs puanlamasında kullanılanlar) burada boş olabilir (nullable): eksikse sunucu alan bazında
/// Türkçe hata döner. Zorunlu: barınma, sağlık ve öncelikli grup soruları (evet/hayır), anne ve babanın hayatta olup
/// olmadığı, (ikisi de hayattaysa) birliktelikleri, ailede engelli birey sorusu, aile geliri, ailenin evi, kardeş sayıları,
/// burs sorusu, çalışma durumu, hane kişi sayısı ve doğruluk beyanı.
/// </summary>
public sealed record InfoFormFields(
    // ---- Fakülte formu: kimlik ve iletişim ----
    string? NationalId,
    BloodType? BloodType,
    string? MobilePhone,
    string? PersonalEmail,
    int? BirthProvinceCode,
    DateOnly? BirthDate,
    string? Nationality,
    StudentHousing? Housing,
    string? HousingOtherDescription,
    int? FamilyProvinceCode,
    string? FamilyAddress,
    string? FamilyPhone,
    string? HighSchool,
    // ---- Fakülte formu: sağlık ve özel durumlar ----
    bool? HasReportedDisability,
    int? DisabilityPercentage,
    string? DisabilityDescription,
    bool? HasChronicCondition,
    string? ChronicConditionDescription,
    bool? IsMartyrOrVeteranRelative,
    bool? GrewUpInStateCare,
    // ---- Fakülte formu: anne-baba ----
    ParentInfo? Mother,
    ParentInfo? Father,
    // ---- Fakülte formu: aile ----
    ParentsRelationship? ParentsRelationship,
    bool? HasDisabledFamilyMember,
    bool? DisabledFamilyMemberIsMother,
    bool? DisabledFamilyMemberIsFather,
    bool? DisabledFamilyMemberIsSibling,
    string? DisabledSiblingDescription,
    decimal? HouseholdMonthlyIncome,
    FamilyHome? FamilyHome,
    bool? OwnsSummerHouse,
    bool? OwnsShop,
    bool? OwnsRentalHouse,
    bool? OwnsCar,
    int? SiblingsInPrimarySchool,
    int? SiblingsInHighSchool,
    int? SiblingsInUniversityInCity,
    int? SiblingsInUniversityOutOfCity,
    int? SiblingCount,
    // ---- Burs değerlendirme bilgileri ----
    // Burslar (5.5): satırlar ayrı uçlardan eklenir/silinir; bu soru yalnızca "alıyor mu"
    bool? ReceivesScholarship,
    StudentEmployment? Employment,
    decimal? StudentMonthlyIncome,
    int? HouseholdSize,
    int? RealEstateCount,
    int? VehicleCount,
    bool? HasUnreportedHealthIssue,
    string? UnreportedHealthIssueDescription,
    bool? IsNationalAthlete,
    bool? IsDisasterVictim,
    // ---- Salı revizyonu (madde 1): ailenin yaşadığı ülke ve (yurt dışıysa) şehir ----
    // Sonda ve varsayılanlı: bu alanları göndermeyen istemciler (mobil) için ülke Türkiye sayılır.
    string? FamilyCountryCode = null,
    string? FamilyCity = null);

/// <summary>Formu gönderme isteği: alanlar + "bilgilerin doğru olduğunu beyan ederim" onayı (zorunlu).</summary>
public sealed record InfoFormRequest(InfoFormFields Fields, bool DeclarationAccepted);

/// <summary>Taslak kaydı (8.2): alanlar boş olabilir; beyan gönderirken istenir.</summary>
public sealed record InfoFormDraftRequest(InfoFormFields Fields);

/// <summary>
/// Formun görüntülenmesi. Form henüz doldurulmadıysa Fields boştur (null); burs satırları formdan bağımsız olduğu için
/// her zaman döner. İl adları ekranda kolaylık olsun diye ayrıca döner. CanEdit yalnızca öğrencinin kendisi için true'dur.
/// PhotoUploadedAt: fotoğraf varsa yüklenme zamanı (5.6); fotoğrafın kendisi ayrı, yetkili uçtan okunur.
/// Status ve Completion (8.2): taslak mı gönderildi mi, doluluk yüzdesi ve eksik zorunlu alanlar (adımlarıyla).
/// SubmittedAt taslakta boştur.
/// </summary>
public sealed record InfoFormResponse(
    int StudentId,
    InfoFormFields? Fields,
    string? BirthProvinceName,
    /// <summary>Ailenin yaşadığı yerin adı: Türkiye'de il ("Konya"), yurt dışında "Berlin, Almanya".</summary>
    string? FamilyProvinceName,
    DateTime? SubmittedAt,
    DateTime? UpdatedAt,
    bool CanEdit,
    IReadOnlyList<ScholarshipItem> Scholarships,
    DateTime? PhotoUploadedAt,
    InfoFormStatus Status,
    InfoFormCompletionResult Completion);

/// <summary>Burs satırı. Name: KYK için sabit ad, "Diğer" için öğrencinin yazdığı kurum adı.</summary>
public sealed record ScholarshipItem(int Id, ScholarshipType Type, string Name, decimal MonthlyAmount, bool IsRepayable);

/// <summary>Yeni burs satırı. InstitutionName ve IsRepayable yalnızca "Diğer" için (zorunlu); KYK'da yok sayılır.</summary>
public sealed record ScholarshipRequest(ScholarshipType? Type, string? InstitutionName, decimal? MonthlyAmount, bool? IsRepayable);
