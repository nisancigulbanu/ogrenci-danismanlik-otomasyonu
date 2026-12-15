using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.InfoForms;

/// <summary>Formun durumu (8.2): hiç açılmadı, taslak (zorunlu alanlar eksik olabilir) ya da gönderildi.</summary>
public enum InfoFormStatus
{
    NotStarted,
    Draft,
    Submitted
}

/// <summary>Doldurulmamış zorunlu alan: anahtar API'deki JSON alan adıdır (hata eşlemesi için), Step formdaki adımdır (1–5).</summary>
public sealed record MissingField(string Key, string Label, int Step);

/// <summary>
/// Formun doluluğu. Percent = doldurulan zorunlu alan ÷ bu öğrenci için geçerli zorunlu alan (aşağı yuvarlanır; 100 yalnızca
/// hepsi doluyken). Missing adım sırasındadır.
/// </summary>
public sealed record InfoFormCompletionResult(int Percent, int Filled, int Required, IReadOnlyList<MissingField> Missing)
{
    public bool IsComplete => Missing.Count == 0;
}

/// <summary>
/// Bilgi formunun zorunlu alanları ve doluluk yüzdesi (8.2). Listeyi kullanıcı onayladı (bkz. docs/planlar/8.2):
/// burs puanlamasının kullandığı alanlar, iletişim (öğrenci ve aile telefonu, kişisel e-posta) ve filtrelerin kullandığı
/// alanlar (doğum tarihi ve yeri, ailenin ili). Koşullu alanlar yalnızca koşulları sağlanınca sayılır (ör. engel oranı
/// yalnızca "engelliyim" denince). Beyan kutusu yüzdeye girmez.
/// Tek kaynak burasıdır: gönderme sırasındaki "zorunludur" hataları da buradan üretilir; web ve mobil yüzdeyi hesaplamaz.
/// </summary>
public static class InfoFormCompletion
{
    public const int StepCount = 5;

    /// <summary>Adım adları (web ve mobil aynı sırayı kullanır).</summary>
    public static readonly IReadOnlyList<string> StepTitles =
    [
        "Kimlik ve iletişim",
        "Adres, sağlık ve özel durumlar",
        "Anne-baba",
        "Aile ve ekonomik durum",
        "Burs değerlendirme"
    ];

    private sealed record Requirement(string Key, string Label, int Step, Func<InfoFormFields, int, bool> Applies, Func<InfoFormFields, int, bool> Filled);

    private static Requirement Always(string key, string label, int step, Func<InfoFormFields, bool> filled) =>
        new(key, label, step, (_, _) => true, (f, _) => filled(f));

    private static Requirement When(string key, string label, int step, Func<InfoFormFields, bool> applies, Func<InfoFormFields, bool> filled) =>
        new(key, label, step, (f, _) => applies(f), (f, _) => filled(f));

    private static bool Has(string? text) => !string.IsNullOrWhiteSpace(text);

    private static readonly Requirement[] Requirements =
    [
        // 1. Kimlik ve iletişim
        Always("mobilePhone", "Cep telefonu", 1, f => Has(f.MobilePhone)),
        Always("personalEmail", "Kişisel e-posta", 1, f => Has(f.PersonalEmail)),
        Always("birthDate", "Doğum tarihi", 1, f => f.BirthDate is not null),
        Always("birthProvinceCode", "Doğum yeri", 1, f => f.BirthProvinceCode is not null),

        // 2. Adres, sağlık ve özel durumlar
        Always("housing", "Kaldığınız yer", 2, f => f.Housing is not null),
        When("housingOtherDescription", "Kaldığınız yerin açıklaması", 2,
            f => f.Housing == StudentHousing.Other, f => Has(f.HousingOtherDescription)),
        Always("familyProvinceCode", "Ailenin yaşadığı il / şehir", 2,
            f => InfoFormRules.IsTurkey(f.FamilyCountryCode) ? f.FamilyProvinceCode is not null : Has(f.FamilyCity)),
        Always("familyPhone", "Ailenin telefonu", 2, f => Has(f.FamilyPhone)),
        Always("hasReportedDisability", "Engel durumu", 2, f => f.HasReportedDisability is not null),
        When("disabilityPercentage", "Engel oranı", 2, f => f.HasReportedDisability == true, f => f.DisabilityPercentage is not null),
        Always("hasChronicCondition", "Kronik hastalık durumu", 2, f => f.HasChronicCondition is not null),
        Always("isMartyrOrVeteranRelative", "Şehit veya gazi çocuğu sorusu", 2, f => f.IsMartyrOrVeteranRelative is not null),
        Always("grewUpInStateCare", "Yetiştirme yurdu sorusu", 2, f => f.GrewUpInStateCare is not null),

        // 3. Anne-baba
        Always("mother.isAlive", "Anne hayatta mı", 3, f => f.Mother?.IsAlive is not null),
        Always("father.isAlive", "Baba hayatta mı", 3, f => f.Father?.IsAlive is not null),
        When("parentsRelationship", "Anne-babanın durumu", 3,
            f => f.Mother?.IsAlive == true && f.Father?.IsAlive == true, f => f.ParentsRelationship is not null),

        // 4. Aile ve ekonomik durum
        Always("hasDisabledFamilyMember", "Ailede engelli birey sorusu", 4, f => f.HasDisabledFamilyMember is not null),
        When("disabledFamilyMemberWho", "Engelli bireyin kim olduğu", 4, f => f.HasDisabledFamilyMember == true,
            f => f.DisabledFamilyMemberIsMother == true || f.DisabledFamilyMemberIsFather == true || f.DisabledFamilyMemberIsSibling == true),
        Always("householdMonthlyIncome", "Ailenin ortalama aylık geliri", 4, f => f.HouseholdMonthlyIncome is not null),
        Always("familyHome", "Ailenin oturduğu ev", 4, f => f.FamilyHome is not null),
        Always("siblingsInPrimarySchool", "Okul öncesi, ilköğretim ve ortaokulda okuyan kardeş sayısı", 4, f => f.SiblingsInPrimarySchool is not null),
        Always("siblingsInHighSchool", "Lise ve açık öğretimde okuyan kardeş sayısı", 4, f => f.SiblingsInHighSchool is not null),
        Always("siblingsInUniversityInCity", "Üniversitede (kent içi) okuyan kardeş sayısı", 4, f => f.SiblingsInUniversityInCity is not null),
        Always("siblingsInUniversityOutOfCity", "Üniversitede (kent dışı) okuyan kardeş sayısı", 4, f => f.SiblingsInUniversityOutOfCity is not null),
        Always("siblingCount", "Toplam kardeş sayısı", 4, f => f.SiblingCount is not null),

        // 5. Burs değerlendirme
        Always("receivesScholarship", "Burs/kredi sorusu", 5, f => f.ReceivesScholarship is not null),
        new("scholarships", "Aldığınız burs ve krediler", 5, (f, _) => f.ReceivesScholarship == true, (_, rows) => rows > 0),
        Always("employment", "Çalışma durumunuz", 5, f => f.Employment is not null),
        When("studentMonthlyIncome", "Aylık geliriniz", 5,
            f => f.Employment is { } e && e != StudentEmployment.None, f => f.StudentMonthlyIncome is not null),
        Always("householdSize", "Hanedeki kişi sayısı", 5, f => f.HouseholdSize is not null),
        Always("realEstateCount", "Gayrimenkul sayısı", 5, f => f.RealEstateCount is not null),
        Always("vehicleCount", "Araç sayısı", 5, f => f.VehicleCount is not null),
        Always("hasUnreportedHealthIssue", "Raporsuz sağlık sorunu sorusu", 5, f => f.HasUnreportedHealthIssue is not null),
        Always("isNationalAthlete", "Milli sporcu sorusu", 5, f => f.IsNationalAthlete is not null),
        Always("isDisasterVictim", "Afetzede sorusu", 5, f => f.IsDisasterVictim is not null)
    ];

    /// <summary>Koşulsuz zorunlu alan sayısı (testler ve belgeler için).</summary>
    public static int UnconditionalCount => Requirements.Count(r => r.Applies(EmptyFields, 0));

    /// <summary>Hiç doldurulmamış form (açılmamış formun yüzdesi için).</summary>
    public static readonly InfoFormFields EmptyFields = new(
        null, null, null, null, null, null, null, null, null, null, null, null, null,
        null, null, null, null, null, null, null,
        null, null,
        null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null,
        null, null, null, null, null, null, null, null, null, null);

    /// <param name="scholarshipCount">Öğrencinin burs satırı sayısı ("Evet" deyip satır eklememek eksik sayılır).</param>
    public static InfoFormCompletionResult Compute(InfoFormFields fields, int scholarshipCount)
    {
        var applicable = Requirements.Where(r => r.Applies(fields, scholarshipCount)).ToList();
        var missing = applicable
            .Where(r => !r.Filled(fields, scholarshipCount))
            .Select(r => new MissingField(r.Key, r.Label, r.Step))
            .ToList();
        var filled = applicable.Count - missing.Count;
        var percent = applicable.Count == 0 ? 100 : filled * 100 / applicable.Count;
        return new InfoFormCompletionResult(percent, filled, applicable.Count, missing);
    }

    /// <summary>Kayıtlı formun doluluğu; form yoksa (açılmamış) boş formunki.</summary>
    public static InfoFormCompletionResult Compute(StudentInfoForm? form, int scholarshipCount) =>
        Compute(form is null ? EmptyFields : InfoFormRules.ToFields(form), scholarshipCount);

    public static InfoFormStatus StatusOf(StudentInfoForm? form) =>
        form is null ? InfoFormStatus.NotStarted : form.SubmittedAt is null ? InfoFormStatus.Draft : InfoFormStatus.Submitted;
}
