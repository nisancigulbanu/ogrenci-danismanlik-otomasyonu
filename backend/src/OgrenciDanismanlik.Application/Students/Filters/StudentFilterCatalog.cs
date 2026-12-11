using System.Globalization;
using System.Linq.Expressions;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.InfoForms;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Students.Filters;

/// <summary>
/// Özel (dinamik) filtrenin alan kataloğu (8.3, K-157). Kullanıcı yalnızca buradaki izinli alanlara göre filtreler;
/// sütun adı istekten alınıp sorguya konmaz. Her alanın nasıl sorgulanacağını bu sınıf tanımlar:
/// <list type="bullet">
/// <item>OBİS ve danışmanlık alanları öğrenci üzerinde SQL ifadesidir.</item>
/// <item>Bilgi formu alanları yalnızca GÖNDERİLMİŞ formda aranır (K-155); formu olmayan ya da taslaktaki öğrenci "≠" dahil
/// hiçbir koşula girmez. İstisna "cevaplanmamış": taslağı da görür (taslakta doldurulmuş alan cevaplanmış sayılır).</item>
/// <item>Burs puanı, yemek bursu ihtiyacı ve form doluluğu saklanmaz; servis kalan adaylarda hesaplayıp bellekte süzer.</item>
/// </list>
/// T.C. no, telefon, e-posta, adres, ad-soyad ve serbest açıklama metinleri bilinçli olarak katalogda yoktur (KVKK).
/// Değerler sorguya sabit olarak, alanın kendi türünde girer (metin birleştirme yok).
/// </summary>
public static class StudentFilterCatalog
{
    public const int MaxConditions = 10;
    private const int MaxChoiceValues = 81;

    // ---- Gruplar ----
    private const string ObisGroup = "OBS";
    private const string PersonalGroup = "Bilgi formu — kişisel";
    private const string HealthGroup = "Bilgi formu — sağlık";
    private const string FamilyGroup = "Bilgi formu — aile ve ekonomik durum";
    private const string FormGroup = "Form ve burs";
    private const string CounselingGroup = "Danışmanlık";

    // Seçenek adları alanlardan ÖNCE tanımlanır: statik alanlar yazıldıkları sırayla başlatılır
    // =====================================================================================================
    // Türkçe seçenek adları (web ve mobildeki adlarla aynı)
    // =====================================================================================================

    private static readonly Dictionary<StudentStatus, string> StatusLabels = new()
    {
        [StudentStatus.Active] = "Aktif",
        [StudentStatus.Frozen] = "Kaydı dondurulmuş",
        [StudentStatus.Graduated] = "Mezun",
        [StudentStatus.Withdrawn] = "Kaydı silinmiş",
        [StudentStatus.Erasmus] = "Erasmus",
        [StudentStatus.Farabi] = "Farabi",
        [StudentStatus.Mevlana] = "Mevlana",
        [StudentStatus.TransferredOut] = "Yatay geçiş",
        [StudentStatus.DisciplinarySuspension] = "Disiplin uzaklaştırması"
    };

    private static readonly Dictionary<EducationType, string> EducationTypeLabels = new()
    {
        [EducationType.Day] = "I. öğretim",
        [EducationType.Evening] = "II. öğretim"
    };

    private static readonly Dictionary<BloodType, string> BloodTypeLabels = new()
    {
        [BloodType.APositive] = "A Rh+", [BloodType.ANegative] = "A Rh-",
        [BloodType.BPositive] = "B Rh+", [BloodType.BNegative] = "B Rh-",
        [BloodType.AbPositive] = "AB Rh+", [BloodType.AbNegative] = "AB Rh-",
        [BloodType.ZeroPositive] = "0 Rh+", [BloodType.ZeroNegative] = "0 Rh-"
    };

    private static readonly Dictionary<StudentHousing, string> HousingLabels = new()
    {
        [StudentHousing.WithFamily] = "Ailesinin yanında",
        [StudentHousing.KykDormitory] = "KYK yurdu",
        [StudentHousing.PrivateDormitory] = "Özel yurt",
        [StudentHousing.StudentHouse] = "Öğrenci evi",
        [StudentHousing.Other] = "Diğer"
    };

    private static readonly Dictionary<ParentsRelationship, string> RelationshipLabels = new()
    {
        [ParentsRelationship.Together] = "Birlikte",
        [ParentsRelationship.Divorced] = "Boşanmış",
        [ParentsRelationship.Separated] = "Ayrı yaşıyor"
    };

    private static readonly Dictionary<EducationLevel, string> EducationLabels = new()
    {
        [EducationLevel.None] = "Okur-yazar değil / okul bitirmedi",
        [EducationLevel.Primary] = "İlkokul",
        [EducationLevel.Middle] = "Ortaokul",
        [EducationLevel.HighSchool] = "Lise",
        [EducationLevel.Associate] = "Ön lisans",
        [EducationLevel.Bachelor] = "Lisans",
        [EducationLevel.Postgraduate] = "Yüksek lisans / doktora"
    };

    private static readonly Dictionary<FamilyHome, string> FamilyHomeLabels = new()
    {
        [FamilyHome.Owned] = "Kendi evi",
        [FamilyHome.RentFree] = "Lojman / kira ödemeden",
        [FamilyHome.Mortgaged] = "Kredi ödemeli kendi evi",
        [FamilyHome.Rented] = "Kira"
    };

    private static readonly Dictionary<StudentEmployment, string> EmploymentLabels = new()
    {
        [StudentEmployment.None] = "Çalışmıyor",
        [StudentEmployment.PartTime] = "Yarı zamanlı",
        [StudentEmployment.FullTimeInsured] = "Sigortalı tam zamanlı"
    };

    private static readonly Dictionary<InfoFormStatus, string> FormStatusLabels = new()
    {
        [InfoFormStatus.Submitted] = "Gönderildi",
        [InfoFormStatus.Draft] = "Taslak",
        [InfoFormStatus.NotStarted] = "Açılmadı"
    };

    /// <summary>Bellekte süzülen (saklanmayan) değerler.</summary>
    public enum ComputedValue
    {
        ScholarshipScore,
        NeedsMealScholarship,
        FormPercent
    }

    /// <summary>Alanın tanımı: katalogda görünen bilgi + sorgulama yolu (tam olarak biri dolu).</summary>
    private sealed record FieldDef(FilterFieldInfo Info, Type ValueType)
    {
        /// <summary>Öğrenci üzerinde SQL ifadesi (db gerektirebilir: sayılar, son görüşme).</summary>
        public Func<IApplicationDbContext, LambdaExpression>? StudentSelector { get; init; }

        /// <summary>Gönderilmiş form üzerinde SQL ifadesi.</summary>
        public LambdaExpression? FormSelector { get; init; }

        /// <summary>Kendi kuralı olan alanlar (yaş, form durumu, KYK).</summary>
        public Func<StudentFilterCondition, IApplicationDbContext, DateOnly, Expression<Func<Student, bool>>>? Custom { get; init; }

        public ComputedValue? Computed { get; init; }
    }

    private static readonly FilterOperatorInfo[] OperatorInfos =
    [
        new("eq", "="), new("ne", "≠"), new("gt", ">"), new("gte", "≥"), new("lt", "<"), new("lte", "≤"),
        new("between", "arasında"), new("in", "şunlardan biri"), new("nin", "şunlardan biri değil"),
        new("empty", "cevaplanmamış")
    ];

    private static readonly Dictionary<string, FilterOperator> OperatorsByKey = new()
    {
        ["eq"] = FilterOperator.Eq, ["ne"] = FilterOperator.Ne, ["gt"] = FilterOperator.Gt, ["gte"] = FilterOperator.Gte,
        ["lt"] = FilterOperator.Lt, ["lte"] = FilterOperator.Lte, ["between"] = FilterOperator.Between,
        ["in"] = FilterOperator.In, ["nin"] = FilterOperator.NotIn, ["empty"] = FilterOperator.Empty
    };

    private static string KeyOf(FilterOperator op) => OperatorsByKey.Single(p => p.Value == op).Key;

    private static readonly string[] NumberOps = ["eq", "ne", "gt", "gte", "lt", "lte", "between"];
    private static readonly string[] BoolOps = ["eq"];
    private static readonly string[] ChoiceOps = ["in", "nin"];
    private static readonly IReadOnlyList<FieldDef> Defs = BuildDefs();
    private static readonly Dictionary<string, FieldDef> DefsByKey = Defs.ToDictionary(d => d.Info.Key);

    /// <summary>Katalog (GET /api/students/filter-fields).</summary>
    public static StudentFilterCatalogResponse Catalog { get; } =
        new(Defs.Select(d => d.Info).ToList(), OperatorInfos, MaxConditions);

    /// <summary>Alan bellekte mi süzülüyor? (Servis bu koşulları SQL'den sonra uygular.)</summary>
    public static ComputedValue? ComputedOf(StudentFilterCondition condition) => DefsByKey[condition.Field].Computed;

    // =====================================================================================================
    // Alanlar
    // =====================================================================================================

    private static List<FieldDef> BuildDefs()
    {
        var defs = new List<FieldDef>();

        // ---- OBS (salt okunur, OBİS'ten) ----
        defs.Add(Number("gpa", "GANO", ObisGroup, 0, 4, decimals: 2, obis: true).OnStudent(_ => (Expression<Func<Student, decimal?>>)(s => s.Gpa)));
        defs.Add(Number("classYear", "Sınıf", ObisGroup, 1, 8, obis: true).OnStudent(_ => (Expression<Func<Student, int>>)(s => s.ClassYear)));
        defs.Add(Number("totalEcts", "Toplam AKTS", ObisGroup, 0, 1000, obis: true).OnStudent(_ => (Expression<Func<Student, int>>)(s => s.TotalEcts)));
        defs.Add(Number("currentTermEcts", "Bu dönem AKTS", ObisGroup, 0, 200, obis: true).OnStudent(_ => (Expression<Func<Student, int>>)(s => s.CurrentTermEcts)));
        defs.Add(Date("enrolledOn", "Kayıt tarihi", ObisGroup, obis: true).OnStudent(_ => (Expression<Func<Student, DateOnly>>)(s => s.EnrolledOn)));
        defs.Add(Choice<StudentStatus>("obisStatus", "Öğrenim durumu", ObisGroup, StatusLabels, obis: true).OnStudent(_ => (Expression<Func<Student, StudentStatus>>)(s => s.Status)));
        defs.Add(Choice<EducationType>("educationType", "Öğretim türü", ObisGroup, EducationTypeLabels, obis: true).OnStudent(_ => (Expression<Func<Student, EducationType>>)(s => s.EducationType)));
        defs.Add(Bool("canGraduate", "Mezun olabilir", ObisGroup, obis: true).OnStudent(_ => (Expression<Func<Student, bool>>)(s => s.CanGraduate)));
        defs.Add(Bool("disciplinaryPenalty", "Disiplin cezası", ObisGroup, obis: true).OnStudent(_ => (Expression<Func<Student, bool>>)(s => s.HasDisciplinaryPenalty)));
        defs.Add(Bool("exceedsNormalDuration", "Süre aşımı", ObisGroup, obis: true).OnStudent(_ => (Expression<Func<Student, bool>>)(s => s.ExceedsNormalDuration)));

        // ---- Bilgi formu: kişisel ----
        defs.Add(Number("age", "Yaş", PersonalGroup, 15, 100, unit: "yaş", empty: true) with { Custom = AgePredicate });
        defs.Add(Province("birthProvince", "Doğum yeri (il)").OnForm(f => f.BirthProvinceCode));
        defs.Add(Province("familyProvince", "Ailenin ili").OnForm(f => f.FamilyProvinceCode));
        defs.Add(Choice<StudentHousing>("housing", "Kaldığı yer", PersonalGroup, HousingLabels, empty: true).OnForm(f => f.Housing));
        defs.Add(Bool("martyrOrVeteranRelative", "Şehit/gazi yakını", PersonalGroup, empty: true).OnForm(f => f.IsMartyrOrVeteranRelative));
        defs.Add(Bool("grewUpInStateCare", "Yetiştirme yurdunda büyüdü", PersonalGroup, empty: true).OnForm(f => f.GrewUpInStateCare));
        defs.Add(Bool("nationalAthlete", "Milli sporcu", PersonalGroup, empty: true).OnForm(f => f.IsNationalAthlete));
        defs.Add(Bool("disasterVictim", "Afetzede", PersonalGroup, empty: true).OnForm(f => f.IsDisasterVictim));

        // ---- Bilgi formu: sağlık (yalnızca evet/hayır ve oran; açıklama metinleri yok, kullanıcı kararı) ----
        defs.Add(Bool("reportedDisability", "Resmi (raporlu) engel", HealthGroup, empty: true).OnForm(f => f.HasReportedDisability));
        defs.Add(Number("disabilityPercentage", "Engel oranı", HealthGroup, 0, 100, unit: "%", empty: true).OnForm(f => f.DisabilityPercentage));
        defs.Add(Bool("chronicCondition", "Kronik hastalık", HealthGroup, empty: true).OnForm(f => f.HasChronicCondition));
        defs.Add(Bool("unreportedHealthIssue", "Raporsuz sağlık sorunu", HealthGroup, empty: true).OnForm(f => f.HasUnreportedHealthIssue));
        defs.Add(Bool("disabledFamilyMember", "Ailede engelli birey", HealthGroup, empty: true).OnForm(f => f.HasDisabledFamilyMember));
        defs.Add(Choice<BloodType>("bloodType", "Kan grubu", HealthGroup, BloodTypeLabels, empty: true).OnForm(f => f.BloodType));

        // ---- Bilgi formu: aile ve ekonomik durum ----
        defs.Add(Bool("motherAlive", "Anne hayatta", FamilyGroup, empty: true).OnForm(f => f.MotherIsAlive));
        defs.Add(Bool("fatherAlive", "Baba hayatta", FamilyGroup, empty: true).OnForm(f => f.FatherIsAlive));
        defs.Add(Choice<ParentsRelationship>("parentsRelationship", "Anne-baba birlikteliği", FamilyGroup, RelationshipLabels, empty: true).OnForm(f => f.ParentsRelationship));
        defs.Add(Choice<EducationLevel>("motherEducation", "Anne eğitim durumu", FamilyGroup, EducationLabels, empty: true).OnForm(f => f.MotherEducation));
        defs.Add(Choice<EducationLevel>("fatherEducation", "Baba eğitim durumu", FamilyGroup, EducationLabels, empty: true).OnForm(f => f.FatherEducation));
        defs.Add(Bool("motherSocialSecurity", "Anne sosyal güvence", FamilyGroup, empty: true).OnForm(f => f.MotherHasSocialSecurity));
        defs.Add(Bool("fatherSocialSecurity", "Baba sosyal güvence", FamilyGroup, empty: true).OnForm(f => f.FatherHasSocialSecurity));
        defs.Add(Money("householdIncome", "Aile aylık geliri").OnForm(f => f.HouseholdMonthlyIncome));
        defs.Add(Number("householdSize", "Hane kişi sayısı", FamilyGroup, 1, 30, empty: true).OnForm(f => f.HouseholdSize));
        defs.Add(Money("perCapitaIncome", "Kişi başı gelir")
            .OnForm(f => f.HouseholdSize > 0 ? f.HouseholdMonthlyIncome / f.HouseholdSize : (decimal?)null));
        defs.Add(Choice<FamilyHome>("familyHome", "Ailenin evi", FamilyGroup, FamilyHomeLabels, empty: true).OnForm(f => f.FamilyHome));
        defs.Add(Bool("ownsSummerHouse", "Yazlık", FamilyGroup).OnForm(f => f.OwnsSummerHouse));
        defs.Add(Bool("ownsShop", "Dükkân", FamilyGroup).OnForm(f => f.OwnsShop));
        defs.Add(Bool("ownsRentalHouse", "Kiraya verilen ev", FamilyGroup).OnForm(f => f.OwnsRentalHouse));
        defs.Add(Bool("ownsCar", "Araba", FamilyGroup).OnForm(f => f.OwnsCar));
        defs.Add(Number("siblingCount", "Kardeş sayısı", FamilyGroup, 0, 30, empty: true).OnForm(f => f.SiblingCount));
        defs.Add(Number("studyingSiblings", "Okuyan kardeş sayısı", FamilyGroup, 0, 30, empty: true)
            .OnForm(f => f.SiblingsInPrimarySchool + f.SiblingsInHighSchool + f.SiblingsInUniversityInCity + f.SiblingsInUniversityOutOfCity));
        defs.Add(Number("realEstateCount", "Gayrimenkul sayısı", FamilyGroup, 0, 100, empty: true).OnForm(f => f.RealEstateCount));
        defs.Add(Number("vehicleCount", "Araç sayısı", FamilyGroup, 0, 100, empty: true).OnForm(f => f.VehicleCount));
        defs.Add(Choice<StudentEmployment>("employment", "Çalışma durumu", FamilyGroup, EmploymentLabels, empty: true).OnForm(f => f.Employment));
        defs.Add(Money("studentIncome", "Öğrencinin aylık geliri").OnForm(f => f.StudentMonthlyIncome));

        // ---- Form ve burs ----
        defs.Add(Choice<InfoFormStatus>("formStatus", "Form durumu", FormGroup, FormStatusLabels) with { Custom = FormStatusPredicate });
        defs.Add(Number("formPercent", "Form doluluğu", FormGroup, 0, 100, unit: "%") with { Computed = ComputedValue.FormPercent });
        defs.Add(Bool("receivesScholarship", "Burs/kredi alıyor", FormGroup, empty: true).OnForm(f => f.ReceivesScholarship));
        defs.Add(Number("scholarshipCount", "Burs/kredi satırı sayısı", FormGroup, 0, 20)
            .OnStudent(db => (Expression<Func<Student, int>>)(s => db.StudentScholarships.Count(x => x.StudentId == s.Id))));
        defs.Add(Bool("kyk", "KYK bursu/kredisi alıyor", FormGroup) with { Custom = KykPredicate });
        defs.Add(Number("scholarshipScore", "Burs puanı", FormGroup, 0, 120) with { Computed = ComputedValue.ScholarshipScore });
        defs.Add(Bool("needsMealScholarship", "Yemek bursu ihtiyacı", FormGroup) with { Computed = ComputedValue.NeedsMealScholarship });

        // ---- Danışmanlık ----
        defs.Add(Bool("followUp", "Takipte", CounselingGroup).OnStudent(db => StudentAttention.LatestNoteRequiresFollowUp(db)));
        defs.Add(Number("openAlerts", "Açık uyarı sayısı", CounselingGroup, 0, 100)
            .OnStudent(db => (Expression<Func<Student, int>>)(s => db.Alerts.Count(a => a.StudentId == s.Id && a.ResolvedAt == null))));
        defs.Add(Number("meetingCount", "Görüşme sayısı", CounselingGroup, 0, 1000)
            .OnStudent(db => (Expression<Func<Student, int>>)(s => db.MeetingNotes.Count(n => n.StudentId == s.Id))));
        defs.Add(Date("lastMeetingDate", "Son görüşme tarihi", CounselingGroup, empty: true)
            .OnStudent(db => (Expression<Func<Student, DateOnly?>>)(s =>
                db.MeetingNotes.Where(n => n.StudentId == s.Id).Max(n => (DateOnly?)n.MeetingDate))));
        defs.Add(Number("noShowCount", "Gelmediği randevu sayısı", CounselingGroup, 0, 1000)
            .OnStudent(db => (Expression<Func<Student, int>>)(s =>
                db.Appointments.Count(a => a.StudentId == s.Id && a.Status == AppointmentStatus.NoShow))));

        return defs;
    }

    // ---- Alan kurucuları ----

    private static string[] WithEmpty(string[] ops, bool empty) => empty ? [.. ops, "empty"] : ops;

    private static FieldDef Number(string key, string label, string group, decimal min, decimal max,
        int decimals = 0, string? unit = null, bool obis = false, bool empty = false) =>
        new(new FilterFieldInfo(key, label, group, obis, FilterFieldType.Number, WithEmpty(NumberOps, empty), null, min, max, decimals, unit),
            decimals > 0 ? typeof(decimal) : typeof(int));

    private static FieldDef Money(string key, string label) =>
        Number(key, label, FamilyGroup, 0, 10_000_000, decimals: 2, unit: "₺", empty: true);

    private static FieldDef Date(string key, string label, string group, bool obis = false, bool empty = false) =>
        new(new FilterFieldInfo(key, label, group, obis, FilterFieldType.Date, WithEmpty(NumberOps, empty), null, null, null, 0, null),
            typeof(DateOnly));

    private static FieldDef Bool(string key, string label, string group, bool obis = false, bool empty = false) =>
        new(new FilterFieldInfo(key, label, group, obis, FilterFieldType.Boolean, WithEmpty(BoolOps, empty),
            [new("true", "Evet"), new("false", "Hayır")], null, null, 0, null), typeof(bool));

    private static FieldDef Choice<TEnum>(string key, string label, string group, IReadOnlyDictionary<TEnum, string> labels,
        bool obis = false, bool empty = false) where TEnum : struct, Enum =>
        new(new FilterFieldInfo(key, label, group, obis, FilterFieldType.Choice, WithEmpty(ChoiceOps, empty),
            labels.Select(p => new FilterOption(p.Key.ToString(), p.Value)).ToList(), null, null, 0, null), typeof(TEnum));

    private static FieldDef Province(string key, string label) =>
        new(new FilterFieldInfo(key, label, PersonalGroup, false, FilterFieldType.Choice, WithEmpty(ChoiceOps, true),
            Provinces.All.Select(p => new FilterOption(p.Code.ToString(CultureInfo.InvariantCulture), p.Name)).ToList(),
            null, null, 0, null), typeof(int));

    private static FieldDef OnStudent(this FieldDef def, Func<IApplicationDbContext, LambdaExpression> selector) =>
        def with { StudentSelector = selector };

    private static FieldDef OnForm<T>(this FieldDef def, Expression<Func<StudentInfoForm, T>> selector) =>
        def with { FormSelector = selector };

    // =====================================================================================================
    // Ayrıştırma ve doğrulama
    // =====================================================================================================

    /// <summary>
    /// Sorgudaki koşulları ("alan:işlem:değer") ayrıştırır ve doğrular. Hata varsa Türkçe mesaj döner, koşul dönmez.
    /// Değer biçimi: ondalık için nokta (3.30), tarih yyyy-MM-dd, evet/hayır true/false, çoklu seçim virgülle (42,6),
    /// "arasında" iki nokta ile (10..20). "empty" değer almaz.
    /// </summary>
    public static (IReadOnlyList<StudentFilterCondition> Conditions, string? Error) Parse(IReadOnlyList<string>? raw)
    {
        var items = (raw ?? []).Where(r => !string.IsNullOrWhiteSpace(r)).Select(r => r.Trim()).ToList();
        if (items.Count > MaxConditions)
        {
            return ([], $"En fazla {MaxConditions} özel koşul eklenebilir.");
        }
        var result = new List<StudentFilterCondition>();
        foreach (var item in items)
        {
            var (condition, error) = ParseOne(item);
            if (error is not null)
            {
                return ([], error);
            }
            result.Add(condition!);
        }
        return (result, null);
    }

    private static (StudentFilterCondition? Condition, string? Error) ParseOne(string raw)
    {
        var parts = raw.Split(':', 3);
        if (parts.Length < 2)
        {
            return (null, $"Koşul anlaşılamadı: '{raw}'. Biçim: alan:işlem:değer (ör. gpa:gt:3.30).");
        }
        if (!DefsByKey.TryGetValue(parts[0], out var def))
        {
            return (null, $"Bilinmeyen filtre alanı: '{parts[0]}'.");
        }
        var label = def.Info.Label;
        if (!def.Info.Operators.Contains(parts[1]) || !OperatorsByKey.TryGetValue(parts[1], out var op))
        {
            return (null, $"'{label}' için bu işlem kullanılamaz: '{parts[1]}'.");
        }
        var text = parts.Length == 3 ? parts[2].Trim() : "";
        if (op == FilterOperator.Empty)
        {
            return text.Length == 0
                ? (new StudentFilterCondition(def.Info.Key, op, [], raw), null)
                : (null, $"'{label}' için \"cevaplanmamış\" koşulu değer almaz.");
        }
        if (text.Length == 0)
        {
            return (null, $"'{label}' için bir değer girin.");
        }

        string[] texts = op switch
        {
            FilterOperator.Between => text.Split("..", 2),
            FilterOperator.In or FilterOperator.NotIn => text.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries),
            _ => [text]
        };
        if (op == FilterOperator.Between && texts.Length != 2)
        {
            return (null, $"'{label}' için aralığı alt..üst biçiminde girin (ör. 10..20).");
        }
        if (texts.Length is 0 or > MaxChoiceValues)
        {
            return (null, $"'{label}' için en az bir, en fazla {MaxChoiceValues} seçenek seçin.");
        }

        var values = new List<object>();
        foreach (var t in texts)
        {
            var (value, error) = ParseValue(def, t.Trim());
            if (error is not null)
            {
                return (null, error);
            }
            if (!values.Contains(value!))
            {
                values.Add(value!);
            }
        }
        if (op == FilterOperator.Between)
        {
            if (values.Count == 1)
            {
                values.Add(values[0]);
            }
            if (((IComparable)values[0]).CompareTo(values[1]) > 0)
            {
                return (null, $"'{label}' için aralığın alt sınırı üst sınırdan büyük olamaz.");
            }
        }
        return (new StudentFilterCondition(def.Info.Key, op, values, raw), null);
    }

    private static (object? Value, string? Error) ParseValue(FieldDef def, string text)
    {
        var info = def.Info;
        switch (info.Type)
        {
            case FilterFieldType.Number:
            {
                if (!decimal.TryParse(text, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number)
                    || decimal.Round(number, info.Decimals) != number)
                {
                    return (null, info.Decimals == 0
                        ? $"'{info.Label}' tam sayı olmalıdır."
                        : $"'{info.Label}' en fazla {info.Decimals} ondalık basamaklı bir sayı olmalıdır (ör. 3.30).");
                }
                if (number < info.Min || number > info.Max)
                {
                    return (null, $"'{info.Label}' {Format(info.Min)} ile {Format(info.Max)} arasında olmalıdır.");
                }
                return (def.ValueType == typeof(int) ? (object)(int)number : number, null);
            }
            case FilterFieldType.Date:
                return DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
                    && date.Year is >= 1900 and <= 2100
                    ? (date, null)
                    : (null, $"'{info.Label}' için geçerli bir tarih girin (yyyy-AA-gg).");
            case FilterFieldType.Boolean:
                return text switch
                {
                    "true" => (true, null),
                    "false" => (false, null),
                    _ => (null, $"'{info.Label}' için değer true ya da false olmalıdır.")
                };
            default:
            {
                var option = info.Options!.FirstOrDefault(o => o.Value == text);
                if (option is null)
                {
                    return (null, $"'{info.Label}' için geçersiz seçenek: '{text}'.");
                }
                return (def.ValueType == typeof(int)
                    ? (object)int.Parse(option.Value, CultureInfo.InvariantCulture)
                    : Enum.Parse(def.ValueType, option.Value), null);
            }
        }
    }

    private static string Format(decimal? value) => value?.ToString("0.##", CultureInfo.InvariantCulture) ?? "";

    // =====================================================================================================
    // Uygulama (SQL)
    // =====================================================================================================

    /// <summary>
    /// SQL'e çevrilebilen koşulu sorguya ekler. Bellekte süzülen (ComputedOf != null) koşullara çağrılmaz.
    /// </summary>
    public static IQueryable<Student> Apply(IQueryable<Student> students, StudentFilterCondition condition,
        IApplicationDbContext db, DateOnly today)
    {
        var def = DefsByKey[condition.Field];
        if (def.Custom is { } custom)
        {
            return students.Where(custom(condition, db, today));
        }
        if (def.StudentSelector is { } studentSelector)
        {
            var selector = studentSelector(db);
            var body = condition.Operator == FilterOperator.Empty
                ? IsNull(selector.Body)
                : Compare(selector.Body, condition);
            return students.Where(Expression.Lambda<Func<Student, bool>>(body, selector.Parameters));
        }
        if (def.FormSelector is { } formSelector)
        {
            if (condition.Operator == FilterOperator.Empty)
            {
                // Cevaplanmamış: taslak dahil hiçbir formda bu alan dolu değil (formu hiç olmayan öğrenci de)
                var answered = Expression.Lambda<Func<StudentInfoForm, bool>>(
                    Expression.Not(IsNull(formSelector.Body)), formSelector.Parameters);
                return students.Where(Not(AnyForm(db, answered, submittedOnly: false)));
            }
            var predicate = Expression.Lambda<Func<StudentInfoForm, bool>>(Compare(formSelector.Body, condition), formSelector.Parameters);
            return students.Where(AnyForm(db, predicate, submittedOnly: true));
        }
        throw new InvalidOperationException($"'{condition.Field}' alanı SQL'de uygulanamaz (bellekte süzülür).");
    }

    /// <summary>Bellekte süzülen değerin koşulu sağlayıp sağlamadığı (değer yoksa sağlamaz).</summary>
    public static bool Matches(StudentFilterCondition condition, object? value)
    {
        if (value is null)
        {
            return false;
        }
        int Cmp(object other) => Convert.ToDecimal(value, CultureInfo.InvariantCulture)
            .CompareTo(Convert.ToDecimal(other, CultureInfo.InvariantCulture));
        var v = condition.Values;
        return condition.Operator switch
        {
            FilterOperator.Eq => value is bool b ? b.Equals(v[0]) : Cmp(v[0]) == 0,
            FilterOperator.Ne => Cmp(v[0]) != 0,
            FilterOperator.Gt => Cmp(v[0]) > 0,
            FilterOperator.Gte => Cmp(v[0]) >= 0,
            FilterOperator.Lt => Cmp(v[0]) < 0,
            FilterOperator.Lte => Cmp(v[0]) <= 0,
            FilterOperator.Between => Cmp(v[0]) >= 0 && Cmp(v[1]) <= 0,
            _ => false
        };
    }

    /// <summary>Seçicinin değeri için karşılaştırma ifadesi. "≠" ve "şunlardan biri değil" boş değeri dışarıda bırakır.</summary>
    private static Expression Compare(Expression body, StudentFilterCondition condition)
    {
        Expression C(int i) => Expression.Constant(condition.Values[i], body.Type);
        var nullable = Nullable.GetUnderlyingType(body.Type) is not null;
        Expression NotNull(Expression e) => nullable ? Expression.AndAlso(Expression.Not(IsNull(body)), e) : e;
        return condition.Operator switch
        {
            FilterOperator.Eq => Expression.Equal(body, C(0)),
            FilterOperator.Ne => NotNull(Expression.NotEqual(body, C(0))),
            FilterOperator.Gt => Expression.GreaterThan(body, C(0)),
            FilterOperator.Gte => Expression.GreaterThanOrEqual(body, C(0)),
            FilterOperator.Lt => Expression.LessThan(body, C(0)),
            FilterOperator.Lte => Expression.LessThanOrEqual(body, C(0)),
            FilterOperator.Between => Expression.AndAlso(Expression.GreaterThanOrEqual(body, C(0)), Expression.LessThanOrEqual(body, C(1))),
            FilterOperator.In => Contains(body, condition.Values),
            FilterOperator.NotIn => NotNull(Expression.Not(Contains(body, condition.Values))),
            _ => throw new InvalidOperationException($"İşlem karşılaştırma değil: {condition.Operator}")
        };
    }

    private static Expression Contains(Expression body, IReadOnlyList<object> values)
    {
        var array = Array.CreateInstance(body.Type, values.Count);
        for (var i = 0; i < values.Count; i++)
        {
            array.SetValue(values[i], i);
        }
        var method = typeof(Enumerable).GetMethods()
            .Single(m => m.Name == nameof(Enumerable.Contains) && m.GetParameters().Length == 2)
            .MakeGenericMethod(body.Type);
        return Expression.Call(method, Expression.Constant(array), body);
    }

    private static Expression IsNull(Expression body) =>
        Nullable.GetUnderlyingType(body.Type) is not null || !body.Type.IsValueType
            ? Expression.Equal(body, Expression.Constant(null, body.Type))
            : Expression.Constant(false);

    /// <summary>s => db.StudentInfoForms.Any(f => f.StudentId == s.Id [&amp;&amp; f.SubmittedAt != null] &amp;&amp; predicate(f))</summary>
    private static Expression<Func<Student, bool>> AnyForm(IApplicationDbContext db,
        Expression<Func<StudentInfoForm, bool>> predicate, bool submittedOnly)
    {
        var s = Expression.Parameter(typeof(Student), "s");
        var f = predicate.Parameters[0];
        Expression body = Expression.Equal(Expression.Property(f, nameof(StudentInfoForm.StudentId)), Expression.Property(s, nameof(Domain.Entities.Student.Id)));
        if (submittedOnly)
        {
            body = Expression.AndAlso(body, Expression.NotEqual(
                Expression.Property(f, nameof(StudentInfoForm.SubmittedAt)), Expression.Constant(null, typeof(DateTime?))));
        }
        body = Expression.AndAlso(body, predicate.Body);
        var any = Expression.Call(typeof(Queryable), nameof(Queryable.Any), [typeof(StudentInfoForm)],
            db.StudentInfoForms.AsQueryable().Expression, Expression.Quote(Expression.Lambda<Func<StudentInfoForm, bool>>(body, f)));
        return Expression.Lambda<Func<Student, bool>>(any, s);
    }

    private static Expression<Func<Student, bool>> Not(Expression<Func<Student, bool>> e) =>
        Expression.Lambda<Func<Student, bool>>(Expression.Not(e.Body), e.Parameters);

    private static Expression<Func<Student, bool>> Or(IEnumerable<Expression<Func<Student, bool>>> parts)
    {
        var list = parts.ToList();
        var s = list[0].Parameters[0];
        var body = list.Skip(1).Aggregate(list[0].Body,
            (acc, e) => Expression.OrElse(acc, new ParameterReplacer(e.Parameters[0], s).Visit(e.Body)));
        return Expression.Lambda<Func<Student, bool>>(body, s);
    }

    private sealed class ParameterReplacer(ParameterExpression from, ParameterExpression to) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == from ? to : base.VisitParameter(node);
    }

    // ---- Kendi kuralı olan alanlar ----

    /// <summary>
    /// Yaş saklanmaz; doğum tarihi karşılaştırmasına çevrilir (SQL'de çalışır, İstanbul'a göre bugün):
    /// yaş ≥ n ⇔ doğum ≤ bugün − n yıl; yaş ≤ n ⇔ doğum &gt; bugün − (n+1) yıl.
    /// </summary>
    private static Expression<Func<Student, bool>> AgePredicate(StudentFilterCondition c, IApplicationDbContext db, DateOnly today)
    {
        if (c.Operator == FilterOperator.Empty)
        {
            return Not(AnyForm(db, f => f.BirthDate != null, submittedOnly: false));
        }
        var v = c.Values.Cast<int>().ToList();
        DateOnly AtLeast(int age) => today.AddYears(-age);        // doğum bu tarihte ya da önce ⇔ yaş ≥ age
        DateOnly Above(int age) => today.AddYears(-(age + 1));    // doğum bu tarihten sonra ⇔ yaş ≤ age
        var youngerThan = AtLeast(v[0]);
        var olderThan = Above(v[0]);
        Expression<Func<StudentInfoForm, bool>> predicate = c.Operator switch
        {
            FilterOperator.Eq => Range(v[0], v[0]),
            FilterOperator.Ne => f => f.BirthDate != null && (f.BirthDate > youngerThan || f.BirthDate <= olderThan),
            FilterOperator.Gt => Range(v[0] + 1, null),
            FilterOperator.Gte => Range(v[0], null),
            FilterOperator.Lt => Range(null, v[0] - 1),
            FilterOperator.Lte => Range(null, v[0]),
            FilterOperator.Between => Range(v[0], v[1]),
            _ => throw new InvalidOperationException()
        };
        return AnyForm(db, predicate, submittedOnly: true);

        Expression<Func<StudentInfoForm, bool>> Range(int? min, int? max)
        {
            var upper = min is { } a ? AtLeast(a) : (DateOnly?)null;
            var lower = max is { } b ? Above(b) : (DateOnly?)null;
            return f => f.BirthDate != null && (upper == null || f.BirthDate <= upper) && (lower == null || f.BirthDate > lower);
        }
    }

    /// <summary>Form durumu (8.2 ile aynı tanım): açılmadı / taslak / gönderildi; taslak da sayılır.</summary>
    private static Expression<Func<Student, bool>> FormStatusPredicate(StudentFilterCondition c, IApplicationDbContext db, DateOnly today)
    {
        var forms = db.StudentInfoForms;
        var parts = c.Values.Cast<InfoFormStatus>().Select(status => status switch
        {
            InfoFormStatus.NotStarted => (Expression<Func<Student, bool>>)(s => !forms.Any(x => x.StudentId == s.Id)),
            InfoFormStatus.Draft => s => forms.Any(x => x.StudentId == s.Id && x.SubmittedAt == null),
            _ => s => forms.Any(x => x.StudentId == s.Id && x.SubmittedAt != null)
        });
        var any = Or(parts);
        return c.Operator == FilterOperator.NotIn ? Not(any) : any;
    }

    /// <summary>
    /// KYK bursu ya da kredisi: "evet" satırlardan; "hayır" yalnızca formunu göndermiş öğrencide (5.8'deki "burs almayan" gibi:
    /// formu gönderilmemiş öğrencinin burs durumu bilinmez).
    /// </summary>
    private static Expression<Func<Student, bool>> KykPredicate(StudentFilterCondition c, IApplicationDbContext db, DateOnly today)
    {
        var rows = db.StudentScholarships;
        var forms = db.StudentInfoForms;
        return (bool)c.Values[0]
            ? s => rows.Any(x => x.StudentId == s.Id && (x.Type == ScholarshipType.KykScholarship || x.Type == ScholarshipType.KykLoan))
            : s => forms.Any(x => x.StudentId == s.Id && x.SubmittedAt != null)
                && !rows.Any(x => x.StudentId == s.Id && (x.Type == ScholarshipType.KykScholarship || x.Type == ScholarshipType.KykLoan));
    }
}
