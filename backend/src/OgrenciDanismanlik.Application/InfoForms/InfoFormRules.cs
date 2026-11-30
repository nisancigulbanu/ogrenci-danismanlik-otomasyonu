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
    public const int NotesMaxLength = 1000;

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

        // ---- Kişisel ----
        if (f.BirthDate is { } birthDate && (birthDate > today || birthDate.Year < MinYear))
        {
            errors["birthDate"] = "Doğum tarihi geçerli bir geçmiş tarih olmalıdır.";
        }
        Province(f.BirthProvinceCode, "birthProvinceCode", "Doğum yeri");
        Enum(f.Gender, "gender", "Cinsiyet");
        Enum(f.MaritalStatus, "maritalStatus", "Medeni hâl");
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
        Required(f.Housing, "housing", "Kaldığınız yer");
        Enum(f.Housing, "housing", "Kaldığınız yer");
        MaxLength(f.CurrentAddress, AddressMaxLength, "currentAddress", "Adres");
        MaxLength(f.HighSchool, ShortTextMaxLength, "highSchool", "Mezun olunan lise");
        MaxLength(f.ForeignLanguages, ShortTextMaxLength, "foreignLanguages", "Yabancı dil");
        MaxLength(f.Hobbies, DescriptionMaxLength, "hobbies", "Hobiler");

        // ---- Sağlık ve özel durumlar ----
        Required(f.HasReportedDisability, "hasReportedDisability", "Raporlu engel sorusu");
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
        Required(f.HasUnreportedHealthIssue, "hasUnreportedHealthIssue", "Raporsuz sağlık sorunu sorusu");
        MaxLength(f.UnreportedHealthIssueDescription, DescriptionMaxLength, "unreportedHealthIssueDescription", "Açıklama");
        Required(f.HasChronicCondition, "hasChronicCondition", "Kronik hastalık sorusu");
        MaxLength(f.ChronicConditionDescription, DescriptionMaxLength, "chronicConditionDescription", "Açıklama");
        Required(f.IsMartyrOrVeteranRelative, "isMartyrOrVeteranRelative", "Şehit/gazi yakını sorusu");
        Required(f.GrewUpInStateCare, "grewUpInStateCare", "Devlet koruması sorusu");
        Required(f.IsNationalAthlete, "isNationalAthlete", "Milli sporcu sorusu");
        Required(f.IsDisasterVictim, "isDisasterVictim", "Afetzede sorusu");

        // ---- Anne-baba ----
        ValidateParent(f.Mother, "mother", "Anne", today, errors);
        ValidateParent(f.Father, "father", "Baba", today, errors);
        var bothAlive = f.Mother?.IsAlive == true && f.Father?.IsAlive == true;
        if (bothAlive)
        {
            Required(f.ParentsRelationship, "parentsRelationship", "Anne-babanın durumu");
        }
        Enum(f.ParentsRelationship, "parentsRelationship", "Anne-babanın durumu");

        // ---- Aile ve ekonomik durum ----
        Province(f.FamilyProvinceCode, "familyProvinceCode", "Ailenin yaşadığı il");
        MaxLength(f.FamilyAddress, AddressMaxLength, "familyAddress", "Aile adresi");
        if (f.HouseholdSize is null)
        {
            errors["householdSize"] = "Hanedeki kişi sayısı zorunludur.";
        }
        else if (f.HouseholdSize is < 1 or > MaxPeople)
        {
            errors["householdSize"] = $"Hanedeki kişi sayısı 1 ile {MaxPeople} arasında olmalıdır.";
        }
        Required(f.HouseholdMonthlyIncome, "householdMonthlyIncome", "Hanenin aylık toplam geliri");
        Income(f.HouseholdMonthlyIncome, "householdMonthlyIncome", "Hanenin aylık toplam geliri");
        Required(f.FamilyHome, "familyHome", "Ailenin oturduğu ev");
        Enum(f.FamilyHome, "familyHome", "Ailenin oturduğu ev");
        Count(f.RealEstateCount, "realEstateCount", "Gayrimenkul sayısı", required: false);
        Count(f.VehicleCount, "vehicleCount", "Araç sayısı", required: false);
        Required(f.HasDisabledOrDependentFamilyMember, "hasDisabledOrDependentFamilyMember", "Ailede engelli/bakıma muhtaç birey sorusu");
        MaxLength(f.DisabledOrDependentFamilyMemberDescription, DescriptionMaxLength, "disabledOrDependentFamilyMemberDescription", "Açıklama");
        Count(f.SiblingCount, "siblingCount", "Kardeş sayısı", required: true);
        Count(f.SiblingsInUniversity, "siblingsInUniversity", "Üniversitede okuyan kardeş sayısı", required: true);
        Count(f.SiblingsInHighSchool, "siblingsInHighSchool", "Lisede okuyan kardeş sayısı", required: true);
        Count(f.SiblingsInPrimarySchool, "siblingsInPrimarySchool", "İlköğretimde okuyan kardeş sayısı", required: true);
        if (f.SiblingCount is { } siblings && f.SiblingsInUniversity is { } u && f.SiblingsInHighSchool is { } h
            && f.SiblingsInPrimarySchool is { } p && u + h + p > siblings)
        {
            errors["siblingCount"] = "Okuyan kardeşlerin toplamı kardeş sayısından fazla olamaz.";
        }

        // ---- Öğrencinin geliri ----
        Required(f.Employment, "employment", "Çalışma durumunuz");
        Enum(f.Employment, "employment", "Çalışma durumunuz");
        Income(f.StudentMonthlyIncome, "studentMonthlyIncome", "Aylık geliriniz");

        MaxLength(f.OtherNotes, NotesMaxLength, "otherNotes", "Belirtmek istedikleriniz");
        Required(f.ReceivesScholarship, "receivesScholarship", "Burs/kredi sorusu");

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
        if (parent.Employment is { } employment && !Enum.IsDefined(employment))
        {
            errors[$"{prefix}.employment"] = "Çalışma durumu için geçersiz seçim.";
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
        form.BirthDate = f.BirthDate;
        form.BirthProvinceCode = f.BirthProvinceCode;
        form.Gender = f.Gender;
        form.MaritalStatus = f.MaritalStatus;
        form.BloodType = f.BloodType;
        form.MobilePhone = Clean(f.MobilePhone);
        form.PersonalEmail = Clean(f.PersonalEmail);
        form.Housing = f.Housing!.Value;
        form.CurrentAddress = Clean(f.CurrentAddress);
        form.HighSchool = Clean(f.HighSchool);
        form.ForeignLanguages = Clean(f.ForeignLanguages);
        form.Hobbies = Clean(f.Hobbies);

        form.HasReportedDisability = f.HasReportedDisability!.Value;
        form.DisabilityPercentage = form.HasReportedDisability ? f.DisabilityPercentage : null;
        form.DisabilityDescription = form.HasReportedDisability ? Clean(f.DisabilityDescription) : null;
        form.HasUnreportedHealthIssue = f.HasUnreportedHealthIssue!.Value;
        form.UnreportedHealthIssueDescription = form.HasUnreportedHealthIssue ? Clean(f.UnreportedHealthIssueDescription) : null;
        form.HasChronicCondition = f.HasChronicCondition!.Value;
        form.ChronicConditionDescription = form.HasChronicCondition ? Clean(f.ChronicConditionDescription) : null;
        form.IsMartyrOrVeteranRelative = f.IsMartyrOrVeteranRelative!.Value;
        form.GrewUpInStateCare = f.GrewUpInStateCare!.Value;
        form.IsNationalAthlete = f.IsNationalAthlete!.Value;
        form.IsDisasterVictim = f.IsDisasterVictim!.Value;

        var mother = f.Mother!;
        form.MotherFullName = Clean(mother.FullName);
        form.MotherIsAlive = mother.IsAlive!.Value;
        form.MotherDeathYear = form.MotherIsAlive ? null : mother.DeathYear;
        form.MotherPhone = form.MotherIsAlive ? Clean(mother.Phone) : null;
        form.MotherEducation = mother.Education;
        form.MotherEmployment = form.MotherIsAlive ? mother.Employment : null;
        form.MotherOccupation = form.MotherIsAlive ? Clean(mother.Occupation) : null;
        form.MotherMonthlyIncome = form.MotherIsAlive ? mother.MonthlyIncome : null;

        var father = f.Father!;
        form.FatherFullName = Clean(father.FullName);
        form.FatherIsAlive = father.IsAlive!.Value;
        form.FatherDeathYear = form.FatherIsAlive ? null : father.DeathYear;
        form.FatherPhone = form.FatherIsAlive ? Clean(father.Phone) : null;
        form.FatherEducation = father.Education;
        form.FatherEmployment = form.FatherIsAlive ? father.Employment : null;
        form.FatherOccupation = form.FatherIsAlive ? Clean(father.Occupation) : null;
        form.FatherMonthlyIncome = form.FatherIsAlive ? father.MonthlyIncome : null;

        // Birliktelik yalnızca ikisi de hayattayken anlamlıdır
        form.ParentsRelationship = form.MotherIsAlive && form.FatherIsAlive ? f.ParentsRelationship : null;
        form.FamilyProvinceCode = f.FamilyProvinceCode;
        form.FamilyAddress = Clean(f.FamilyAddress);
        form.HouseholdSize = f.HouseholdSize!.Value;
        form.HouseholdMonthlyIncome = f.HouseholdMonthlyIncome!.Value;
        form.FamilyHome = f.FamilyHome!.Value;
        form.RealEstateCount = f.RealEstateCount ?? 0;
        form.VehicleCount = f.VehicleCount ?? 0;
        form.HasDisabledOrDependentFamilyMember = f.HasDisabledOrDependentFamilyMember!.Value;
        form.DisabledOrDependentFamilyMemberDescription =
            form.HasDisabledOrDependentFamilyMember ? Clean(f.DisabledOrDependentFamilyMemberDescription) : null;
        form.SiblingCount = f.SiblingCount!.Value;
        form.SiblingsInUniversity = f.SiblingsInUniversity!.Value;
        form.SiblingsInHighSchool = f.SiblingsInHighSchool!.Value;
        form.SiblingsInPrimarySchool = f.SiblingsInPrimarySchool!.Value;

        form.Employment = f.Employment!.Value;
        form.StudentMonthlyIncome = form.Employment == StudentEmployment.None ? null : f.StudentMonthlyIncome;
        form.OtherNotes = Clean(f.OtherNotes);
        form.ReceivesScholarship = f.ReceivesScholarship!.Value;
    }

    public static InfoFormFields ToFields(StudentInfoForm form) => new(
        form.BirthDate, form.BirthProvinceCode, form.Gender, form.MaritalStatus, form.BloodType,
        form.MobilePhone, form.PersonalEmail, form.Housing, form.CurrentAddress, form.HighSchool, form.ForeignLanguages, form.Hobbies,
        form.HasReportedDisability, form.DisabilityPercentage, form.DisabilityDescription,
        form.HasUnreportedHealthIssue, form.UnreportedHealthIssueDescription,
        form.HasChronicCondition, form.ChronicConditionDescription,
        form.IsMartyrOrVeteranRelative, form.GrewUpInStateCare, form.IsNationalAthlete, form.IsDisasterVictim,
        new ParentInfo(form.MotherFullName, form.MotherIsAlive, form.MotherDeathYear, form.MotherPhone, form.MotherEducation,
            form.MotherEmployment, form.MotherOccupation, form.MotherMonthlyIncome),
        new ParentInfo(form.FatherFullName, form.FatherIsAlive, form.FatherDeathYear, form.FatherPhone, form.FatherEducation,
            form.FatherEmployment, form.FatherOccupation, form.FatherMonthlyIncome),
        form.ParentsRelationship, form.FamilyProvinceCode, form.FamilyAddress,
        form.HouseholdSize, form.HouseholdMonthlyIncome, form.FamilyHome, form.RealEstateCount, form.VehicleCount,
        form.HasDisabledOrDependentFamilyMember, form.DisabledOrDependentFamilyMemberDescription,
        form.SiblingCount, form.SiblingsInUniversity, form.SiblingsInHighSchool, form.SiblingsInPrimarySchool,
        form.Employment, form.StudentMonthlyIncome, form.OtherNotes, form.ReceivesScholarship);

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    // 10–20 karakter: rakam, boşluk, tire, parantez; başta + olabilir
    [GeneratedRegex(@"^\+?[0-9 ()\-]{10,20}$")]
    private static partial Regex PhonePattern();

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
    private static partial Regex EmailPattern();
}
