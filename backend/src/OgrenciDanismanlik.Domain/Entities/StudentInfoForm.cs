using OgrenciDanismanlik.Domain.Common;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Domain.Entities;

/// <summary>
/// Öğrencinin danışmanlık bilgi formu (5.4). Projenin kendi verisidir; her öğrencinin en fazla bir formu olur
/// (birincil anahtar = StudentId). Formu yalnızca öğrenci doldurur; aktif danışmanı ve bölüm başkanı salt okunur görür.
///
/// KVKK: Form kişisel ve özel nitelikli (sağlık) veri içerir. Bu yüzden sınıfın tamamı [AuditMasked]:
/// değişiklikler AuditLogs'a yazılır ama değerleri yazılmaz (yalnızca hangi alanın değiştiği). TC kimlik no tutulmaz.
/// Anne ve baba bilgileri ayrı tablo yerine Mother*/Father* önekli sütunlardır: her öğrencide tam olarak bir anne
/// ve bir baba satırı olur, ayrı tablo yalnızca birleştirme (join) maliyeti getirirdi.
/// </summary>
[AuditMasked]
public class StudentInfoForm : IAuditedEntity
{
    public int StudentId { get; set; }

    // ---- Kişisel bilgiler ----
    public DateOnly? BirthDate { get; set; }

    /// <summary>Doğum yeri: il plaka kodu (1–81).</summary>
    public int? BirthProvinceCode { get; set; }
    public Gender? Gender { get; set; }
    public MaritalStatus? MaritalStatus { get; set; }
    public BloodType? BloodType { get; set; }
    public string? MobilePhone { get; set; }
    public string? PersonalEmail { get; set; }

    /// <summary>Şu an kaldığı yer (zorunlu; burs puanlamasında kullanılır).</summary>
    public StudentHousing Housing { get; set; }
    public string? CurrentAddress { get; set; }
    public string? HighSchool { get; set; }
    public string? ForeignLanguages { get; set; }
    public string? Hobbies { get; set; }

    // ---- Sağlık ve özel durumlar ----
    /// <summary>Resmi (raporlu) engel.</summary>
    public bool HasReportedDisability { get; set; }
    public int? DisabilityPercentage { get; set; }
    public string? DisabilityDescription { get; set; }

    /// <summary>Raporu olmayan sağlık sorunu ("gayriresmi engel").</summary>
    public bool HasUnreportedHealthIssue { get; set; }
    public string? UnreportedHealthIssueDescription { get; set; }

    /// <summary>Kronik hastalık / sürekli kullanılan ilaç.</summary>
    public bool HasChronicCondition { get; set; }
    public string? ChronicConditionDescription { get; set; }

    // Öncelikli gruplar (burs değerlendirmesinde açıkça işaretlenir)
    public bool IsMartyrOrVeteranRelative { get; set; }
    public bool GrewUpInStateCare { get; set; }
    public bool IsNationalAthlete { get; set; }

    /// <summary>Son bir yıl içinde afetzede.</summary>
    public bool IsDisasterVictim { get; set; }

    // ---- Anne ----
    public string? MotherFullName { get; set; }
    public bool MotherIsAlive { get; set; }
    public int? MotherDeathYear { get; set; }
    public string? MotherPhone { get; set; }
    public EducationLevel? MotherEducation { get; set; }
    public EmploymentStatus? MotherEmployment { get; set; }
    public string? MotherOccupation { get; set; }
    public decimal? MotherMonthlyIncome { get; set; }

    // ---- Baba ----
    public string? FatherFullName { get; set; }
    public bool FatherIsAlive { get; set; }
    public int? FatherDeathYear { get; set; }
    public string? FatherPhone { get; set; }
    public EducationLevel? FatherEducation { get; set; }
    public EmploymentStatus? FatherEmployment { get; set; }
    public string? FatherOccupation { get; set; }
    public decimal? FatherMonthlyIncome { get; set; }

    // ---- Aile ve ekonomik durum ----
    /// <summary>Anne-babanın birlikteliği; ikisi de hayattaysa zorunlu, değilse boş.</summary>
    public ParentsRelationship? ParentsRelationship { get; set; }

    /// <summary>Ailenin yaşadığı il: plaka kodu (1–81).</summary>
    public int? FamilyProvinceCode { get; set; }
    public string? FamilyAddress { get; set; }

    /// <summary>Hanede yaşayan kişi sayısı (öğrenci dahil); kişi başı gelir hesabında kullanılır.</summary>
    public int HouseholdSize { get; set; }

    /// <summary>Hanenin toplam aylık net geliri (TL).</summary>
    public decimal HouseholdMonthlyIncome { get; set; }
    public FamilyHome FamilyHome { get; set; }

    /// <summary>Ailenin oturduğu ev dışındaki gayrimenkul sayısı.</summary>
    public int RealEstateCount { get; set; }
    public int VehicleCount { get; set; }

    /// <summary>Ailede %40 ve üzeri engelli ya da bakıma muhtaç hasta birey.</summary>
    public bool HasDisabledOrDependentFamilyMember { get; set; }
    public string? DisabledOrDependentFamilyMemberDescription { get; set; }

    public int SiblingCount { get; set; }
    public int SiblingsInUniversity { get; set; }
    public int SiblingsInHighSchool { get; set; }

    /// <summary>İlkokul veya ortaokulda okuyan kardeş sayısı.</summary>
    public int SiblingsInPrimarySchool { get; set; }

    // ---- Öğrencinin geliri ----
    public StudentEmployment Employment { get; set; }
    public decimal? StudentMonthlyIncome { get; set; }

    /// <summary>
    /// "Burs veya kredi alıyor musunuz?" (5.5). Satırlar ayrı tabloda (StudentScholarships); bu soru "hiç girmemiş" ile
    /// "almıyor"u ayırır. Evet ise en az bir satır, hayır ise hiç satır olmamalıdır (form kaydedilirken denetlenir).
    /// </summary>
    public bool ReceivesScholarship { get; set; }

    // ---- Diğer ----
    public string? OtherNotes { get; set; }

    /// <summary>Formun ilk gönderildiği an (UTC).</summary>
    public DateTime SubmittedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    public Student Student { get; set; } = null!;
}
