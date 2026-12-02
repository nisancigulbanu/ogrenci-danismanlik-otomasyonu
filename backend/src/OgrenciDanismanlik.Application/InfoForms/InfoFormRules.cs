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

    public static Dictionary<string, string> Validate(InfoFormRequest request, DateOnly today)
    {
        var errors = new Dictionary<string, string>();
        var f = request.Fields;

        void Required(object? value, string key, string label)
        {
            if (value is null)
            {
                errors[key] = $"{label} zorunludur.";
            }
        }

        void MaxLength(string? value, int max, string key, string label)
        {
            if (value is not null && value.Trim().Length > max)
            {
                errors[key] = $"{label} en fazla {max} karakter olabilir.";
            }
        }

        void Count(int? value, string key, string label, bool required)
        {
            if (value is null)
            {
                if (required)
                {
                    errors[key] = $"{label} zorunludur.";
                }
            }
            else if (value < 0 || value > MaxPeople)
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
        Required(f.Housing, "housing", "Kaldığınız yer");
        Enum(f.Housing, "housing", "Kaldığınız yer");
        if (f.Housing == StudentHousing.Other && string.IsNullOrWhiteSpace(f.HousingOtherDescription))
        {
            errors["housingOtherDescription"] = "Kaldığınız yeri yazın.";
        }
        MaxLength(f.HousingOtherDescription, ShortTextMaxLength, "housingOtherDescription", "Kaldığınız yer");
        Province(f.FamilyProvinceCode, "familyProvinceCode", "Ailenin yaşadığı il");
        MaxLength(f.FamilyAddress, AddressMaxLength, "familyAddress", "Aile adresi");
        Phone(f.FamilyPhone, "familyPhone", "Ailenin telefonu");
        MaxLength(f.HighSchool, ShortTextMaxLength, "highSchool", "Önceki mezun olduğu okul");

        // ---- Fakülte formu: sağlık ve özel durumlar ----
        Required(f.HasReportedDisability, "hasReportedDisability", "Engel durumu");
        if (f.HasReportedDisability == true)
        {
            if (f.DisabilityPercentage is null)
            {
                errors["disabilityPercentage"] = "Engel oranı zorunludur.";
            }
            else if (f.DisabilityPercentage is < 1 or > 100)
            {
                errors["disabilityPercentage"] = "Engel oranı 1 ile 100 arasında olmalıdır.";
            }
        }
        MaxLength(f.DisabilityDescription, DescriptionMaxLength, "disabilityDescription", "Açıklama");
        Required(f.HasChronicCondition, "hasChronicCondition", "Kronik hastalık durumu");
        MaxLength(f.ChronicConditionDescription, DescriptionMaxLength, "chronicConditionDescription", "Açıklama");
        Required(f.IsMartyrOrVeteranRelative, "isMartyrOrVeteranRelative", "Şehit veya gazi çocuğu sorusu");
        Required(f.GrewUpInStateCare, "grewUpInStateCare", "Yetiştirme yurdu sorusu");

        // ---- Fakülte formu: anne-baba ----
        ValidateParent(f.Mother, "mother", "Anne", today, errors);
        ValidateParent(f.Father, "father", "Baba", today, errors);
        var bothAlive = f.Mother?.IsAlive == true && f.Father?.IsAlive == true;
        if (bothAlive)
        {
            Required(f.ParentsRelationship, "parentsRelationship", "Anne-babanın durumu");
        }
        Enum(f.ParentsRelationship, "parentsRelationship", "Anne-babanın durumu");

        // ---- Fakülte formu: aile ----
        Required(f.HasDisabledFamilyMember, "hasDisabledFamilyMember", "Ailede engelli birey sorusu");
        if (f.HasDisabledFamilyMember == true
            && f.DisabledFamilyMemberIsMother != true && f.DisabledFamilyMemberIsFather != true && f.DisabledFamilyMemberIsSibling != true)
        {
            errors["hasDisabledFamilyMember"] = "Engelli bireyin anne, baba ya da kardeş olduğunu işaretleyin.";
        }
        MaxLength(f.DisabledSiblingDescription, DescriptionMaxLength, "disabledSiblingDescription", "Açıklama");
        Required(f.HouseholdMonthlyIncome, "householdMonthlyIncome", "Ailenin ortalama aylık geliri");
        Income(f.HouseholdMonthlyIncome, "householdMonthlyIncome", "Ailenin ortalama aylık geliri");
        Required(f.FamilyHome, "familyHome", "Ailenin oturduğu ev");
        Enum(f.FamilyHome, "familyHome", "Ailenin oturduğu ev");
        Count(f.SiblingsInPrimarySchool, "siblingsInPrimarySchool", "Okul öncesi, ilköğretim ve ortaokulda okuyan kardeş sayısı", required: true);
        Count(f.SiblingsInHighSchool, "siblingsInHighSchool", "Lise ve açık öğretimde okuyan kardeş sayısı", required: true);
        Count(f.SiblingsInUniversityInCity, "siblingsInUniversityInCity", "Üniversitede (kent içi) okuyan kardeş sayısı", required: true);
        Count(f.SiblingsInUniversityOutOfCity, "siblingsInUniversityOutOfCity", "Üniversitede (kent dışı) okuyan kardeş sayısı", required: true);
        Count(f.SiblingCount, "siblingCount", "Toplam kardeş sayısı", required: true);
        if (f.SiblingCount is { } siblings && f.SiblingsInPrimarySchool is { } p && f.SiblingsInHighSchool is { } h
            && f.SiblingsInUniversityInCity is { } ui && f.SiblingsInUniversityOutOfCity is { } uo && p + h + ui + uo > siblings)
        {
            errors["siblingCount"] = "Okuyan kardeşlerin toplamı kardeş sayısından fazla olamaz.";
        }

        // ---- Burs değerlendirme bilgileri ----
        Required(f.ReceivesScholarship, "receivesScholarship", "Burs/kredi sorusu");
        Required(f.Employment, "employment", "Çalışma durumunuz");
        Enum(f.Employment, "employment", "Çalışma durumunuz");
        Income(f.StudentMonthlyIncome, "studentMonthlyIncome", "Aylık geliriniz");
        if (f.HouseholdSize is null)
        {
            errors["householdSize"] = "Hanedeki kişi sayısı zorunludur.";
        }
        else if (f.HouseholdSize is < 1 or > MaxPeople)
        {
            errors["householdSize"] = $"Hanedeki kişi sayısı 1 ile {MaxPeople} arasında olmalıdır.";
        }
        Count(f.RealEstateCount, "realEstateCount", "Gayrimenkul sayısı", required: false);
        Count(f.VehicleCount, "vehicleCount", "Araç sayısı", required: false);
        Required(f.HasUnreportedHealthIssue, "hasUnreportedHealthIssue", "Raporsuz sağlık sorunu sorusu");
        MaxLength(f.UnreportedHealthIssueDescription, DescriptionMaxLength, "unreportedHealthIssueDescription", "Açıklama");
        Required(f.IsNationalAthlete, "isNationalAthlete", "Milli sporcu sorusu");
        Required(f.IsDisasterVictim, "isDisasterVictim", "Afetzede sorusu");

        if (!request.DeclarationAccepted)
        {
            errors["declarationAccepted"] = "Bilgilerin doğruluğunu beyan etmeniz gerekiyor.";
        }
        return errors;
    }

    private static void ValidateParent(ParentInfo? parent, string prefix, string label, DateOnly today, Dictionary<string, string> errors)
    {
        if (parent?.IsAlive is null)
        {
            errors[$"{prefix}.isAlive"] = $"{label} hayatta mı sorusu zorunludur.";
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
    /// Doğrulanmış formu entity'ye yazar. Metinler kırpılır, boş metin null olur; bağlı alanlar tutarlı hâle getirilir
    /// (ör. engel yoksa oran ve açıklama silinir, vefat eden ebeveynin telefon/gelir bilgisi tutulmaz).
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
        form.Housing = f.Housing!.Value;
        form.HousingOtherDescription = form.Housing == StudentHousing.Other ? Clean(f.HousingOtherDescription) : null;
        form.FamilyProvinceCode = f.FamilyProvinceCode;
        form.FamilyAddress = Clean(f.FamilyAddress);
        form.FamilyPhone = Clean(f.FamilyPhone);
        form.HighSchool = Clean(f.HighSchool);

        form.HasReportedDisability = f.HasReportedDisability!.Value;
        form.DisabilityPercentage = form.HasReportedDisability ? f.DisabilityPercentage : null;
        form.DisabilityDescription = form.HasReportedDisability ? Clean(f.DisabilityDescription) : null;
        form.HasChronicCondition = f.HasChronicCondition!.Value;
        form.ChronicConditionDescription = form.HasChronicCondition ? Clean(f.ChronicConditionDescription) : null;
        form.IsMartyrOrVeteranRelative = f.IsMartyrOrVeteranRelative!.Value;
        form.GrewUpInStateCare = f.GrewUpInStateCare!.Value;

        var mother = f.Mother!;
        form.MotherFullName = Clean(mother.FullName);
        form.MotherIsAlive = mother.IsAlive!.Value;
        form.MotherDeathYear = form.MotherIsAlive ? null : mother.DeathYear;
        form.MotherPhone = form.MotherIsAlive ? Clean(mother.Phone) : null;
        form.MotherOccupation = form.MotherIsAlive ? Clean(mother.Occupation) : null;
        form.MotherHasSocialSecurity = form.MotherIsAlive ? mother.HasSocialSecurity : null;
        form.MotherWorkplace = form.MotherIsAlive ? Clean(mother.Workplace) : null;
        form.MotherMonthlyIncome = form.MotherIsAlive ? mother.MonthlyIncome : null;
        form.MotherEducation = mother.Education;

        var father = f.Father!;
        form.FatherFullName = Clean(father.FullName);
        form.FatherIsAlive = father.IsAlive!.Value;
        form.FatherDeathYear = form.FatherIsAlive ? null : father.DeathYear;
        form.FatherPhone = form.FatherIsAlive ? Clean(father.Phone) : null;
        form.FatherOccupation = form.FatherIsAlive ? Clean(father.Occupation) : null;
        form.FatherHasSocialSecurity = form.FatherIsAlive ? father.HasSocialSecurity : null;
        form.FatherWorkplace = form.FatherIsAlive ? Clean(father.Workplace) : null;
        form.FatherMonthlyIncome = form.FatherIsAlive ? father.MonthlyIncome : null;
        form.FatherEducation = father.Education;

        // Birliktelik yalnızca ikisi de hayattayken anlamlıdır
        form.ParentsRelationship = form.MotherIsAlive && form.FatherIsAlive ? f.ParentsRelationship : null;
        form.HasDisabledFamilyMember = f.HasDisabledFamilyMember!.Value;
        form.DisabledFamilyMemberIsMother = form.HasDisabledFamilyMember && f.DisabledFamilyMemberIsMother == true;
        form.DisabledFamilyMemberIsFather = form.HasDisabledFamilyMember && f.DisabledFamilyMemberIsFather == true;
        form.DisabledFamilyMemberIsSibling = form.HasDisabledFamilyMember && f.DisabledFamilyMemberIsSibling == true;
        form.DisabledSiblingDescription = form.DisabledFamilyMemberIsSibling ? Clean(f.DisabledSiblingDescription) : null;
        form.HouseholdMonthlyIncome = f.HouseholdMonthlyIncome!.Value;
        form.FamilyHome = f.FamilyHome!.Value;
        form.OwnsSummerHouse = f.OwnsSummerHouse == true;
        form.OwnsShop = f.OwnsShop == true;
        form.OwnsRentalHouse = f.OwnsRentalHouse == true;
        form.OwnsCar = f.OwnsCar == true;
        form.SiblingsInPrimarySchool = f.SiblingsInPrimarySchool!.Value;
        form.SiblingsInHighSchool = f.SiblingsInHighSchool!.Value;
        form.SiblingsInUniversityInCity = f.SiblingsInUniversityInCity!.Value;
        form.SiblingsInUniversityOutOfCity = f.SiblingsInUniversityOutOfCity!.Value;
        form.SiblingCount = f.SiblingCount!.Value;

        form.ReceivesScholarship = f.ReceivesScholarship!.Value;
        form.Employment = f.Employment!.Value;
        form.StudentMonthlyIncome = form.Employment == StudentEmployment.None ? null : f.StudentMonthlyIncome;
        form.HouseholdSize = f.HouseholdSize!.Value;
        form.RealEstateCount = f.RealEstateCount ?? 0;
        form.VehicleCount = f.VehicleCount ?? 0;
        form.HasUnreportedHealthIssue = f.HasUnreportedHealthIssue!.Value;
        form.UnreportedHealthIssueDescription = form.HasUnreportedHealthIssue ? Clean(f.UnreportedHealthIssueDescription) : null;
        form.IsNationalAthlete = f.IsNationalAthlete!.Value;
        form.IsDisasterVictim = f.IsDisasterVictim!.Value;
    }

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
        form.IsDisasterVictim);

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
