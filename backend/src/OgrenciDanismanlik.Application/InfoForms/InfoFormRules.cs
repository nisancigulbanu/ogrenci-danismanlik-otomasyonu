using System.Globalization;
using System.Text.RegularExpressions;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.InfoForms;

/// <summary>
/// Bilgi formu doğrulama ve kaydetme kuralları (sunucu tarafı; web ve mobil aynı kuralları yalnızca kolaylık için tekrarlar).
/// Hatalar alan bazında döner; anahtarlar API'deki JSON alan adlarıdır ("housing", "mother.isAlive" ...).
/// </summary>
public static partial class InfoFormRules
{
    /// <summary>Mesajlardaki sayılar sunucunun dil ayarından bağımsız olarak Türkçe biçimlenir (1.000.000).</summary>
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    public const int NameMaxLength = 100;
    public const int PhoneMaxLength = 20;
    public const int EmailMaxLength = 256;
    public const int AddressMaxLength = 500;
    public const int ShortTextMaxLength = 200;
    public const int DescriptionMaxLength = 500;
    public const int NationalIdLength = 11;
    public const int NationalityMaxLength = 50;

    /// <summary>Hane kişi sayısı ve kardeş sayıları için makul üst sınır.</summary>
    public const int MaxPeople = 30;

    /// <summary>Aylık gelir alanları için üst sınır (yazım hatalarını yakalamak için; TL).</summary>
    public const decimal MaxMonthlyIncome = 10_000_000m;

    private const int MinYear = 1900;

    /// <summary>
    /// Taslak kaydı (8.2): boş alan serbesttir; yalnızca girilen değerlerin biçimi, aralığı ve kendi içindeki tutarlılığı
    /// denetlenir (telefon, T.C. no, uzunluk, sayı aralıkları, okuyan kardeşlerin toplamı).
    /// </summary>
    public static Dictionary<string, string> ValidateFormat(InfoFormFields f, DateOnly today)
    {
        var errors = new Dictionary<string, string>();

        void MaxLength(string? value, int max, string key, string label)
        {
            if (value is not null && value.Trim().Length > max)
            {
                errors[key] = $"{label} en fazla {max} karakter olabilir.";
            }
        }

        void Count(int? value, string key, string label)
        {
            if (value is < 0 or > MaxPeople)
            {
                errors[key] = $"{label} 0 ile {MaxPeople} arasında olmalıdır.";
            }
        }

        void Income(decimal? value, string key, string label)
        {
            if (value is < 0 or > MaxMonthlyIncome)
            {
                errors[key] = $"{label} 0 ile {MaxMonthlyIncome.ToString("N0", Turkish)} TL arasında olmalıdır.";
            }
        }

        void Province(int? code, string key, string label)
        {
            if (code is { } c && !Provinces.IsValid(c))
            {
                errors[key] = $"{label} geçerli bir il olmalıdır.";
            }
        }

        void Phone(string? value, string key, string label)
        {
            if (!string.IsNullOrWhiteSpace(value) && !PhonePattern().IsMatch(value.Trim()))
            {
                errors[key] = $"{label} geçerli bir telefon numarası olmalıdır (ör. 0532 123 45 67).";
            }
        }

        void Enum<T>(T? value, string key, string label) where T : struct, System.Enum
        {
            if (value is { } v && !System.Enum.IsDefined(v))
            {
                errors[key] = $"{label} için geçersiz seçim.";
            }
        }

        // ---- Fakülte formu: kimlik ve iletişim ----
        if (!string.IsNullOrWhiteSpace(f.NationalId) && !IsValidNationalId(f.NationalId.Trim()))
        {
            errors["nationalId"] = "Geçerli bir T.C. kimlik numarası girin (11 hane).";
        }
        Enum(f.BloodType, "bloodType", "Kan grubu");
        Phone(f.MobilePhone, "mobilePhone", "Cep telefonu");
        if (!string.IsNullOrWhiteSpace(f.PersonalEmail))
        {
            var email = f.PersonalEmail.Trim();
            if (email.Length > EmailMaxLength || !EmailPattern().IsMatch(email))
            {
                errors["personalEmail"] = "Geçerli bir e-posta adresi girin.";
            }
        }
        Province(f.BirthProvinceCode, "birthProvinceCode", "Doğum yeri");
        if (f.BirthDate is { } birthDate && (birthDate > today || birthDate.Year < MinYear))
        {
            errors["birthDate"] = "Doğum tarihi geçerli bir geçmiş tarih olmalıdır.";
        }
        MaxLength(f.Nationality, NationalityMaxLength, "nationality", "Uyruk");
        Enum(f.Housing, "housing", "Kaldığınız yer");
        MaxLength(f.HousingOtherDescription, ShortTextMaxLength, "housingOtherDescription", "Kaldığınız yer");
        if (f.FamilyCountryCode is { } countryCode && !Countries.IsValid(countryCode))
        {
            errors["familyCountryCode"] = "Ailenin yaşadığı ülke listeden seçilmelidir.";
        }
        else if (IsTurkey(f.FamilyCountryCode))
        {
            Province(f.FamilyProvinceCode, "familyProvinceCode", "Ailenin yaşadığı il");
        }
        else if (!string.IsNullOrWhiteSpace(f.FamilyCity) && !Countries.IsValidCity(f.FamilyCountryCode!, f.FamilyCity.Trim()))
        {
            errors["familyCity"] = "Ailenin yaşadığı şehir listeden seçilmelidir.";
        }
        MaxLength(f.FamilyAddress, AddressMaxLength, "familyAddress", "Aile adresi");
        Phone(f.FamilyPhone, "familyPhone", "Ailenin telefonu");
        MaxLength(f.HighSchool, ShortTextMaxLength, "highSchool", "Önceki mezun olduğu okul");

        // ---- Fakülte formu: sağlık ve özel durumlar ----
        if (f.HasReportedDisability == true && f.DisabilityPercentage is < 1 or > 100)
        {
            errors["disabilityPercentage"] = "Engel oranı 1 ile 100 arasında olmalıdır.";
        }
        MaxLength(f.DisabilityDescription, DescriptionMaxLength, "disabilityDescription", "Açıklama");
        MaxLength(f.ChronicConditionDescription, DescriptionMaxLength, "chronicConditionDescription", "Açıklama");

        // ---- Fakülte formu: anne-baba ----
        ValidateParent(f.Mother, "mother", today, errors);
        ValidateParent(f.Father, "father", today, errors);
        Enum(f.ParentsRelationship, "parentsRelationship", "Anne-babanın durumu");

        // ---- Fakülte formu: aile ----
        MaxLength(f.DisabledSiblingDescription, DescriptionMaxLength, "disabledSiblingDescription", "Açıklama");
        Income(f.HouseholdMonthlyIncome, "householdMonthlyIncome", "Ailenin ortalama aylık geliri");
        Enum(f.FamilyHome, "familyHome", "Ailenin oturduğu ev");
        Count(f.SiblingsInPrimarySchool, "siblingsInPrimarySchool", "Okul öncesi, ilköğretim ve ortaokulda okuyan kardeş sayısı");
        Count(f.SiblingsInHighSchool, "siblingsInHighSchool", "Lise ve açık öğretimde okuyan kardeş sayısı");
        Count(f.SiblingsInUniversityInCity, "siblingsInUniversityInCity", "Üniversitede (kent içi) okuyan kardeş sayısı");
        Count(f.SiblingsInUniversityOutOfCity, "siblingsInUniversityOutOfCity", "Üniversitede (kent dışı) okuyan kardeş sayısı");
        Count(f.SiblingCount, "siblingCount", "Toplam kardeş sayısı");
        if (!errors.ContainsKey("siblingCount") && f.SiblingCount is { } siblings
            && (f.SiblingsInPrimarySchool ?? 0) + (f.SiblingsInHighSchool ?? 0)
                + (f.SiblingsInUniversityInCity ?? 0) + (f.SiblingsInUniversityOutOfCity ?? 0) > siblings)
        {
            errors["siblingCount"] = "Okuyan kardeşlerin toplamı kardeş sayısından fazla olamaz.";
        }

        // ---- Burs değerlendirme bilgileri ----
        Enum(f.Employment, "employment", "Çalışma durumunuz");
        Income(f.StudentMonthlyIncome, "studentMonthlyIncome", "Aylık geliriniz");
        if (f.HouseholdSize is < 1 or > MaxPeople)
        {
            errors["householdSize"] = $"Hanedeki kişi sayısı 1 ile {MaxPeople} arasında olmalıdır.";
        }
        Count(f.RealEstateCount, "realEstateCount", "Gayrimenkul sayısı");
        Count(f.VehicleCount, "vehicleCount", "Araç sayısı");
        MaxLength(f.UnreportedHealthIssueDescription, DescriptionMaxLength, "unreportedHealthIssueDescription", "Açıklama");
        return errors;
    }

    /// <summary>
    /// Formu gönderme (8.2): biçim denetimi + tüm zorunlu alanlar (InfoFormCompletion) + doğruluk beyanı.
    /// Burs sorusu satırlarla tutarlı olmalıdır ("Evet" ise en az bir satır; "Hayır" ise hiç satır). Satır tutarsızlığı
    /// taslakta da hatadır (SaveDraft bunu ayrıca denetler).
    /// </summary>
    public static Dictionary<string, string> ValidateSubmit(InfoFormRequest request, int scholarshipCount, DateOnly today)
    {
        var errors = ValidateFormat(request.Fields, today);
        foreach (var missing in InfoFormCompletion.Compute(request.Fields, scholarshipCount).Missing)
        {
            var (key, message) = missing.Key switch
            {
                "scholarships" => ("receivesScholarship", "Aldığınız burs ve kredileri aşağıdaki listeye ekleyin."),
                "disabledFamilyMemberWho" => ("hasDisabledFamilyMember", "Engelli bireyin anne, baba ya da kardeş olduğunu işaretleyin."),
                "housingOtherDescription" => (missing.Key, "Kaldığınız yeri yazın."),
                _ => (missing.Key, $"{missing.Label} zorunludur.")
            };
            errors.TryAdd(key, message);
        }
        if (ScholarshipConflict(request.Fields, scholarshipCount) is { } conflict)
        {
            errors.TryAdd("receivesScholarship", conflict);
        }
        if (!request.DeclarationAccepted)
        {
            errors["declarationAccepted"] = "Bilgilerin doğruluğunu beyan etmeniz gerekiyor.";
        }
        return errors;
    }

    /// <summary>"Hayır" deyip satır bırakmak çelişkidir (taslakta da). "Evet" deyip satır eklememek ise yalnızca eksikliktir.</summary>
    public static string? ScholarshipConflict(InfoFormFields f, int scholarshipCount) =>
        f.ReceivesScholarship == false && scholarshipCount > 0
            ? "Listede burs satırları var; \"Evet\"i seçin ya da satırları silin."
            : null;

    private static void ValidateParent(ParentInfo? parent, string prefix, DateOnly today, Dictionary<string, string> errors)
    {
        if (parent is null)
        {
            return;
        }
        if (parent.FullName?.Trim().Length > NameMaxLength)
        {
            errors[$"{prefix}.fullName"] = $"Ad soyad en fazla {NameMaxLength} karakter olabilir.";
        }
        if (parent.IsAlive == false)
        {
            if (parent.DeathYear is { } year && (year < MinYear || year > today.Year))
            {
                errors[$"{prefix}.deathYear"] = $"Vefat yılı {MinYear} ile {today.Year} arasında olmalıdır.";
            }
            return;
        }
        if (!string.IsNullOrWhiteSpace(parent.Phone) && !PhonePattern().IsMatch(parent.Phone.Trim()))
        {
            errors[$"{prefix}.phone"] = "Geçerli bir telefon numarası olmalıdır (ör. 0532 123 45 67).";
        }
        if (parent.Education is { } education && !Enum.IsDefined(education))
        {
            errors[$"{prefix}.education"] = "Öğrenim durumu için geçersiz seçim.";
        }
        if (parent.Workplace?.Trim().Length > NameMaxLength)
        {
            errors[$"{prefix}.workplace"] = $"İş yerinin adı en fazla {NameMaxLength} karakter olabilir.";
        }
        if (parent.Occupation?.Trim().Length > NameMaxLength)
        {
            errors[$"{prefix}.occupation"] = $"Meslek en fazla {NameMaxLength} karakter olabilir.";
        }
        if (parent.MonthlyIncome is < 0 or > MaxMonthlyIncome)
        {
            errors[$"{prefix}.monthlyIncome"] = $"Aylık gelir 0 ile {MaxMonthlyIncome.ToString("N0", Turkish)} TL arasında olmalıdır.";
        }
    }

    /// <summary>
    /// Biçimi denetlenmiş formu entity'ye yazar (taslak ya da gönderim). Boş değerler boş kalır (8.2: "cevaplanmadı").
    /// Metinler kırpılır, boş metin null olur; bağlı alanlar yalnızca cevap kesinse temizlenir (ör. "engelli değilim"
    /// denince oran ve açıklama silinir, vefat eden ebeveynin telefon/gelir bilgisi tutulmaz).
    /// </summary>
    public static void Apply(StudentInfoForm form, InfoFormFields f)
    {
        form.NationalId = Clean(f.NationalId);
        form.BloodType = f.BloodType;
        form.MobilePhone = Clean(f.MobilePhone);
        form.PersonalEmail = Clean(f.PersonalEmail);
        form.BirthProvinceCode = f.BirthProvinceCode;
        form.BirthDate = f.BirthDate;
        form.Nationality = Clean(f.Nationality);
        form.Housing = f.Housing;
        form.HousingOtherDescription = form.Housing == StudentHousing.Other ? Clean(f.HousingOtherDescription) : null;
        // Türkiye: il kodu; başka ülke: şehir. Diğeri temizlenir (ülke değiştirilince eski değer kalmasın).
        // Ülke alanını bilmeyen istemci (mobil) ne ülke ne il gönderirse kayıtlı yurt dışı bilgisi korunur.
        var keepAbroad = f.FamilyCountryCode is null && f.FamilyProvinceCode is null && !IsTurkey(form.FamilyCountryCode);
        if (!keepAbroad)
        {
            var isTurkey = IsTurkey(f.FamilyCountryCode);
            form.FamilyCountryCode = f.FamilyCountryCode ?? (f.FamilyProvinceCode is not null ? Countries.TurkeyCode : null);
            form.FamilyProvinceCode = isTurkey ? f.FamilyProvinceCode : null;
            form.FamilyCity = isTurkey ? null : Clean(f.FamilyCity);
        }
        form.FamilyAddress = Clean(f.FamilyAddress);
        form.FamilyPhone = Clean(f.FamilyPhone);
        form.HighSchool = Clean(f.HighSchool);

        form.HasReportedDisability = f.HasReportedDisability;
        form.DisabilityPercentage = form.HasReportedDisability == true ? f.DisabilityPercentage : null;
        form.DisabilityDescription = form.HasReportedDisability == true ? Clean(f.DisabilityDescription) : null;
        form.HasChronicCondition = f.HasChronicCondition;
        form.ChronicConditionDescription = form.HasChronicCondition == true ? Clean(f.ChronicConditionDescription) : null;
        form.IsMartyrOrVeteranRelative = f.IsMartyrOrVeteranRelative;
        form.GrewUpInStateCare = f.GrewUpInStateCare;

        var mother = f.Mother ?? EmptyParent;
        var motherGone = mother.IsAlive == false;
        form.MotherFullName = Clean(mother.FullName);
        form.MotherIsAlive = mother.IsAlive;
        form.MotherDeathYear = motherGone ? mother.DeathYear : null;
        form.MotherPhone = motherGone ? null : Clean(mother.Phone);
        form.MotherOccupation = motherGone ? null : Clean(mother.Occupation);
        form.MotherHasSocialSecurity = motherGone ? null : mother.HasSocialSecurity;
        form.MotherWorkplace = motherGone ? null : Clean(mother.Workplace);
        form.MotherMonthlyIncome = motherGone ? null : mother.MonthlyIncome;
        form.MotherEducation = mother.Education;

        var father = f.Father ?? EmptyParent;
        var fatherGone = father.IsAlive == false;
        form.FatherFullName = Clean(father.FullName);
        form.FatherIsAlive = father.IsAlive;
        form.FatherDeathYear = fatherGone ? father.DeathYear : null;
        form.FatherPhone = fatherGone ? null : Clean(father.Phone);
        form.FatherOccupation = fatherGone ? null : Clean(father.Occupation);
        form.FatherHasSocialSecurity = fatherGone ? null : father.HasSocialSecurity;
        form.FatherWorkplace = fatherGone ? null : Clean(father.Workplace);
        form.FatherMonthlyIncome = fatherGone ? null : father.MonthlyIncome;
        form.FatherEducation = father.Education;

        // Birliktelik yalnızca ikisi de hayattayken anlamlıdır
        form.ParentsRelationship = form.MotherIsAlive == true && form.FatherIsAlive == true ? f.ParentsRelationship : null;
        form.HasDisabledFamilyMember = f.HasDisabledFamilyMember;
        var hasDisabled = form.HasDisabledFamilyMember == true;
        form.DisabledFamilyMemberIsMother = hasDisabled && f.DisabledFamilyMemberIsMother == true;
        form.DisabledFamilyMemberIsFather = hasDisabled && f.DisabledFamilyMemberIsFather == true;
        form.DisabledFamilyMemberIsSibling = hasDisabled && f.DisabledFamilyMemberIsSibling == true;
        form.DisabledSiblingDescription = form.DisabledFamilyMemberIsSibling ? Clean(f.DisabledSiblingDescription) : null;
        form.HouseholdMonthlyIncome = f.HouseholdMonthlyIncome;
        form.FamilyHome = f.FamilyHome;
        form.OwnsSummerHouse = f.OwnsSummerHouse == true;
        form.OwnsShop = f.OwnsShop == true;
        form.OwnsRentalHouse = f.OwnsRentalHouse == true;
        form.OwnsCar = f.OwnsCar == true;
        form.SiblingsInPrimarySchool = f.SiblingsInPrimarySchool;
        form.SiblingsInHighSchool = f.SiblingsInHighSchool;
        form.SiblingsInUniversityInCity = f.SiblingsInUniversityInCity;
        form.SiblingsInUniversityOutOfCity = f.SiblingsInUniversityOutOfCity;
        form.SiblingCount = f.SiblingCount;

        form.ReceivesScholarship = f.ReceivesScholarship;
        form.Employment = f.Employment;
        form.StudentMonthlyIncome = form.Employment == StudentEmployment.None ? null : f.StudentMonthlyIncome;
        form.HouseholdSize = f.HouseholdSize;
        form.RealEstateCount = f.RealEstateCount;
        form.VehicleCount = f.VehicleCount;
        form.HasUnreportedHealthIssue = f.HasUnreportedHealthIssue;
        form.UnreportedHealthIssueDescription = form.HasUnreportedHealthIssue == true ? Clean(f.UnreportedHealthIssueDescription) : null;
        form.IsNationalAthlete = f.IsNationalAthlete;
        form.IsDisasterVictim = f.IsDisasterVictim;
    }

    private static readonly ParentInfo EmptyParent = new(null, null, null, null, null, null, null, null, null);

    public static InfoFormFields ToFields(StudentInfoForm form) => new(
        form.NationalId, form.BloodType, form.MobilePhone, form.PersonalEmail, form.BirthProvinceCode, form.BirthDate,
        form.Nationality, form.Housing, form.HousingOtherDescription, form.FamilyProvinceCode, form.FamilyAddress, form.FamilyPhone,
        form.HighSchool,
        form.HasReportedDisability, form.DisabilityPercentage, form.DisabilityDescription,
        form.HasChronicCondition, form.ChronicConditionDescription, form.IsMartyrOrVeteranRelative, form.GrewUpInStateCare,
        new ParentInfo(form.MotherFullName, form.MotherPhone, form.MotherOccupation, form.MotherHasSocialSecurity,
            form.MotherWorkplace, form.MotherMonthlyIncome, form.MotherEducation, form.MotherIsAlive, form.MotherDeathYear),
        new ParentInfo(form.FatherFullName, form.FatherPhone, form.FatherOccupation, form.FatherHasSocialSecurity,
            form.FatherWorkplace, form.FatherMonthlyIncome, form.FatherEducation, form.FatherIsAlive, form.FatherDeathYear),
        form.ParentsRelationship, form.HasDisabledFamilyMember, form.DisabledFamilyMemberIsMother,
        form.DisabledFamilyMemberIsFather, form.DisabledFamilyMemberIsSibling, form.DisabledSiblingDescription,
        form.HouseholdMonthlyIncome, form.FamilyHome, form.OwnsSummerHouse, form.OwnsShop, form.OwnsRentalHouse, form.OwnsCar,
        form.SiblingsInPrimarySchool, form.SiblingsInHighSchool, form.SiblingsInUniversityInCity, form.SiblingsInUniversityOutOfCity,
        form.SiblingCount,
        form.ReceivesScholarship, form.Employment, form.StudentMonthlyIncome, form.HouseholdSize, form.RealEstateCount,
        form.VehicleCount, form.HasUnreportedHealthIssue, form.UnreportedHealthIssueDescription, form.IsNationalAthlete,
        form.IsDisasterVictim,
        form.FamilyCountryCode,
        form.FamilyCity);

    /// <summary>Ülke kodu boşsa (eski kayıt ya da ülke sormayan istemci) Türkiye sayılır.</summary>
    public static bool IsTurkey(string? countryCode) => countryCode is null or Countries.TurkeyCode;

    /// <summary>
    /// T.C. kimlik numarası denetimi: 11 rakam, ilki 0 değil; 10. hane = ((1,3,5,7,9. hanelerin toplamı × 7)
    /// − (2,4,6,8. hanelerin toplamı)) mod 10; 11. hane = ilk 10 hanenin toplamı mod 10.
    /// </summary>
    public static bool IsValidNationalId(string value)
    {
        if (value.Length != NationalIdLength || !value.All(char.IsAsciiDigit) || value[0] == '0')
        {
            return false;
        }
        var d = value.Select(c => c - '0').ToArray();
        var odd = d[0] + d[2] + d[4] + d[6] + d[8];
        var even = d[1] + d[3] + d[5] + d[7];
        var tenth = ((odd * 7 - even) % 10 + 10) % 10;
        var eleventh = d.Take(10).Sum() % 10;
        return d[9] == tenth && d[10] == eleventh;
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    // 10–20 karakter: rakam, boşluk, tire, parantez; başta + olabilir
    [GeneratedRegex(@"^\+?[0-9 ()\-]{10,20}$")]
    private static partial Regex PhonePattern();

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
    private static partial Regex EmailPattern();
}
