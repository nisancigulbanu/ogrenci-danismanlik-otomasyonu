using OgrenciDanismanlik.Domain.Common;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Domain.Entities;

/// <summary>
/// Öğrencinin bilgi formu. Projenin kendi verisidir; her öğrencinin en fazla bir formu olur (birincil anahtar = StudentId).
/// Formu yalnızca öğrenci doldurur; aktif danışmanı ve bölüm başkanı salt okunur görür.
///
/// İki bölümden oluşur (6.1):
/// 1. Fakülte formu (TF-ÖİŞL-13): satırlar fakültenin basılı formuyla birebir aynıdır; PDF çıktısı bu formatta üretilir.
///    Ad, öğrenci no, bölüm, öğretim türü ve GANO OBİS'ten gelir, burada tutulmaz.
/// 2. Burs değerlendirme bilgileri: fakülte formunda olmayan ama burs puanlamasının (5.7) ihtiyaç duyduğu alanlar.
///
/// KVKK: Form kişisel ve özel nitelikli (sağlık) veri ve TC kimlik no içerir. Sınıfın tamamı [AuditMasked]:
/// değişiklikler AuditLogs'a yazılır ama değerleri yazılmaz (yalnızca hangi alanın değiştiği).
/// Taslak (8.2): zorunlu alanların sütunları boş olabilir; "cevaplanmadı" ile "hayır" böylece ayrılır. Hangi alanların
/// zorunlu olduğu ve doluluk yüzdesi Application'daki InfoFormCompletion'dadır.
/// Anne ve baba bilgileri ayrı tablo yerine Mother*/Father* önekli sütunlardır: her öğrencide tam olarak bir anne
/// ve bir baba satırı olur, ayrı tablo yalnızca birleştirme (join) maliyeti getirirdi.
/// </summary>
[AuditMasked]
public class StudentInfoForm : IAuditedEntity
{
    public int StudentId { get; set; }

    // ================= 1. Fakülte formu (TF-ÖİŞL-13) =================

    // ---- Kimlik ve iletişim ----
    /// <summary>T.C. kimlik no (11 hane, kontrol haneleri doğrulanır). Yalnızca öğrenci, aktif danışman ve bölüm başkanı görür.</summary>
    public string? NationalId { get; set; }
    public BloodType? BloodType { get; set; }
    public string? MobilePhone { get; set; }
    public string? PersonalEmail { get; set; }

    /// <summary>Doğum yeri: il plaka kodu (1–81).</summary>
    public int? BirthProvinceCode { get; set; }
    public DateOnly? BirthDate { get; set; }
    public string? Nationality { get; set; }

    /// <summary>"Adresi" satırı: ev / KYK yurdu / özel yurt / diğer (zorunlu; burs puanlamasında kullanılır).</summary>
    public StudentHousing? Housing { get; set; }

    /// <summary>"Diğer" seçildiyse açıklaması.</summary>
    public string? HousingOtherDescription { get; set; }

    /// <summary>
    /// Ailenin yaşadığı ülke: ISO kodu (ör. TR, DE). Boşsa (eski kayıt) Türkiye sayılır. Türkiye ise il
    /// <see cref="FamilyProvinceCode"/> alanında, başka ülkeyse şehir <see cref="FamilyCity"/> alanında tutulur.
    /// </summary>
    public string? FamilyCountryCode { get; set; }

    /// <summary>Ailenin yaşadığı il: plaka kodu (1–81), yalnızca Türkiye için; 5.8'deki "ailenin ili" filtresi kullanır.</summary>
    public int? FamilyProvinceCode { get; set; }

    /// <summary>Yurt dışındaki şehir: ülkenin şehir listesindeki ad (serbest yazım yok).</summary>
    public string? FamilyCity { get; set; }
    public string? FamilyAddress { get; set; }
    public string? FamilyPhone { get; set; }

    /// <summary>Önceki mezun olduğu okul.</summary>
    public string? HighSchool { get; set; }

    // ---- Sağlık ve özel durumlar ----
    /// <summary>Engel durumu (raporlu): yok / % ... oranında ... engelliyim.</summary>
    public bool? HasReportedDisability { get; set; }
    public int? DisabilityPercentage { get; set; }
    public string? DisabilityDescription { get; set; }

    public bool? HasChronicCondition { get; set; }
    public string? ChronicConditionDescription { get; set; }

    /// <summary>Şehit veya gazi çocuğu (öncelikli grup).</summary>
    public bool? IsMartyrOrVeteranRelative { get; set; }

    /// <summary>Yetiştirme yurdunda kaldı (öncelikli grup).</summary>
    public bool? GrewUpInStateCare { get; set; }

    // ---- Anne ----
    public string? MotherFullName { get; set; }
    public string? MotherPhone { get; set; }
    public string? MotherOccupation { get; set; }
    public bool? MotherHasSocialSecurity { get; set; }
    public string? MotherWorkplace { get; set; }
    public decimal? MotherMonthlyIncome { get; set; }
    public EducationLevel? MotherEducation { get; set; }
    public bool? MotherIsAlive { get; set; }
    public int? MotherDeathYear { get; set; }

    // ---- Baba ----
    public string? FatherFullName { get; set; }
    public string? FatherPhone { get; set; }
    public string? FatherOccupation { get; set; }
    public bool? FatherHasSocialSecurity { get; set; }
    public string? FatherWorkplace { get; set; }
    public decimal? FatherMonthlyIncome { get; set; }
    public EducationLevel? FatherEducation { get; set; }
    public bool? FatherIsAlive { get; set; }
    public int? FatherDeathYear { get; set; }

    // ---- Aile ve ekonomik durum ----
    /// <summary>Anne-babanın birlikteliği; ikisi de hayattaysa zorunlu, değilse boş.</summary>
    public ParentsRelationship? ParentsRelationship { get; set; }

    /// <summary>"Ailede engelli birey var mı?" Hayır = "YOK". Evet ise en az biri işaretlenir: anne, baba, kardeş.</summary>
    public bool? HasDisabledFamilyMember { get; set; }
    public bool DisabledFamilyMemberIsMother { get; set; }
    public bool DisabledFamilyMemberIsFather { get; set; }
    public bool DisabledFamilyMemberIsSibling { get; set; }

    /// <summary>Formdaki "KARDEŞ: ..." açıklaması.</summary>
    public string? DisabledSiblingDescription { get; set; }

    /// <summary>Ailenin ortalama aylık geliri (maaş/ücret, kira, yan gelir vb.; TL).</summary>
    public decimal? HouseholdMonthlyIncome { get; set; }
    public FamilyHome? FamilyHome { get; set; }

    // Ailenin sahip olduğu (hisseli ya da bütün)
    public bool OwnsSummerHouse { get; set; }
    public bool OwnsShop { get; set; }
    public bool OwnsRentalHouse { get; set; }
    public bool OwnsCar { get; set; }

    /// <summary>Okul öncesi, ilköğretim ve ortaokulda okuyan kardeş sayısı.</summary>
    public int? SiblingsInPrimarySchool { get; set; }

    /// <summary>Lise ve açık öğretimde okuyan kardeş sayısı.</summary>
    public int? SiblingsInHighSchool { get; set; }
    public int? SiblingsInUniversityInCity { get; set; }
    public int? SiblingsInUniversityOutOfCity { get; set; }

    /// <summary>Toplam kardeş sayısı.</summary>
    public int? SiblingCount { get; set; }

    /// <summary>Üniversitede okuyan kardeşlerin toplamı (kent içi + kent dışı); burs puanlaması bunu kullanır. Saklanmaz.</summary>
    public int SiblingsInUniversity => (SiblingsInUniversityInCity ?? 0) + (SiblingsInUniversityOutOfCity ?? 0);

    // Formun son üç satırı (burs / öğrenim kredisi / çalışma ve miktarları) ayrıca tutulmaz:
    // burs satırlarından (StudentScholarships) ve aşağıdaki çalışma bilgisinden türetilir.

    // ================= 2. Burs değerlendirme bilgileri =================

    /// <summary>
    /// "Burs veya kredi alıyor musunuz?" (5.5). Satırlar ayrı tabloda (StudentScholarships); bu soru "hiç girmemiş" ile
    /// "almıyor"u ayırır. Evet ise en az bir satır, hayır ise hiç satır olmamalıdır (form kaydedilirken denetlenir).
    /// </summary>
    public bool? ReceivesScholarship { get; set; }

    public StudentEmployment? Employment { get; set; }
    public decimal? StudentMonthlyIncome { get; set; }

    /// <summary>Hanede yaşayan kişi sayısı (öğrenci dahil); kişi başı gelir hesabında kullanılır.</summary>
    public int? HouseholdSize { get; set; }

    /// <summary>Ailenin oturduğu ev dışındaki gayrimenkul sayısı (ön eleme ve puanlama sayı ister).</summary>
    public int? RealEstateCount { get; set; }
    public int? VehicleCount { get; set; }

    /// <summary>Raporu olmayan sağlık sorunu ("gayriresmi engel"); 5.8 filtresi kullanır.</summary>
    public bool? HasUnreportedHealthIssue { get; set; }
    public string? UnreportedHealthIssueDescription { get; set; }

    // Öncelikli gruplar (fakülte formunda yok)
    public bool? IsNationalAthlete { get; set; }

    /// <summary>Son bir yıl içinde afetzede.</summary>
    public bool? IsDisasterVictim { get; set; }

    /// <summary>
    /// Formun ilk gönderildiği an (UTC). Boşsa form taslaktır (8.2): öğrenci adım adım doldurur, zorunlu alanlar boş
    /// olabilir. Burs puanı, PDF ve forma dayanan filtreler yalnızca gönderilmiş formu kullanır.
    /// </summary>
    public DateTime? SubmittedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    public Student Student { get; set; } = null!;
}
