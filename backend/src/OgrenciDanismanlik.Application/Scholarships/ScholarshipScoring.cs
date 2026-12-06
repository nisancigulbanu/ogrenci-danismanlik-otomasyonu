using System.Globalization;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Scholarships;

/// <summary>Bir kategorinin puanı. Points null: hesaplanamadı (Detail nedenini söyler).</summary>
public sealed record ScoreCategory(string Code, string Title, int? Points, int Max, string Detail);

/// <summary>
/// Öğrencinin burs puanı (5.7). Total null ise puan hesaplanamadı (Reason). Total, ek puan dahil 100'de kesilir.
/// NeedsMealScholarship: Total eşiğin ÜSTÜNDE ise true (eşit olmak yetmez).
/// </summary>
public sealed record ScholarshipScore(
    int StudentId,
    int? Total,
    int Threshold,
    bool? NeedsMealScholarship,
    string? Reason,
    IReadOnlyList<ScoreCategory> Categories,
    IReadOnlyList<string> PriorityGroups,
    int PriorityBonus,
    IReadOnlyList<string> Warnings);

/// <summary>Puan hesabının girdisi: OBİS'ten öğrenci bilgileri + bilgi formu + burs satırları.</summary>
public sealed record ScoringInput(
    int StudentId,
    int ClassYear,
    decimal? Gpa,
    bool HasDisciplinaryPenalty,
    bool ExceedsNormalDuration,
    StudentInfoForm? Form,
    IReadOnlyList<StudentScholarship> Scholarships);

/// <summary>
/// Burs puanlaması: hocanın "Genel Burs Değerlendirme Formu" (100 puan). Saf hesap (veritabanı yok, birim testli).
/// Yorumlar (kullanıcı onaylı, K-133): B ve C'deki koşullar toplanır ve üst sınırda kesilir; E'de birden fazla koşul
/// tutarsa en düşük puan alınır; ön eleme yalnızca uyarıdır, öğrenciyi elemez.
/// </summary>
public static class ScholarshipScoring
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    public static ScholarshipScore Calculate(ScholarshipScoringConfig c, ScoringInput input)
    {
        var warnings = PreScreeningWarnings(c, input);
        var f = input.Form;
        if (f is null)
        {
            return new ScholarshipScore(input.StudentId, null, c.NeedThreshold, null,
                "Öğrenci bilgi formunu henüz göndermedi; puan hesaplanamıyor.", [], [], 0, warnings);
        }

        var categories = new List<ScoreCategory>
        {
            Income(c, f),
            Family(c, f),
            Housing(c, f),
            Siblings(c, f),
            IncomeStatus(c, f, input.Scholarships),
            Gpa(c, input)
        };

        var priority = PriorityGroups(f);
        var bonus = priority.Count > 0 ? c.PriorityBonus : 0;
        if (categories.Any(k => k.Points is null))
        {
            return new ScholarshipScore(input.StudentId, null, c.NeedThreshold, null,
                "Net asgari ücret ayarlardan girilmeli; kişi başı gelir ve toplam puan hesaplanamıyor.",
                categories, priority, bonus, warnings);
        }

        var total = Math.Min(100, categories.Sum(k => k.Points!.Value) + bonus);
        return new ScholarshipScore(input.StudentId, total, c.NeedThreshold, total > c.NeedThreshold, null,
            categories, priority, bonus, warnings);
    }

    private static ScoreCategory Income(ScholarshipScoringConfig c, StudentInfoForm f)
    {
        const string title = "Kişi başı gelir";
        var perPerson = (f.HouseholdMonthlyIncome ?? 0) / Math.Max(1, f.HouseholdSize ?? 1);
        if (c.NetMinimumWage is not { } wage || wage <= 0)
        {
            return new ScoreCategory("A", title, null, c.IncomeMax,
                $"kişi başı {Money(perPerson)}; net asgari ücret ayarlarda girilmemiş");
        }
        var percent = perPerson / wage * 100;
        var points = percent < c.IncomeBand1Percent ? c.IncomeBand1Points
            : percent <= c.IncomeBand2Percent ? c.IncomeBand2Points
            : percent <= c.IncomeBand3Percent ? c.IncomeBand3Points
            : percent <= c.IncomeBand4Percent ? c.IncomeBand4Points
            : c.IncomeAbovePoints;
        return new ScoreCategory("A", title, Math.Min(points, c.IncomeMax), c.IncomeMax,
            $"kişi başı {Money(perPerson)}, net asgari ücretin {PercentWithSuffix(Math.Round(percent, 1, MidpointRounding.AwayFromZero))}");
    }

    private static ScoreCategory Family(ScholarshipScoringConfig c, StudentInfoForm f)
    {
        var parts = new List<(string Text, int Points)>();
        var deceased = (f.MotherIsAlive == false ? 1 : 0) + (f.FatherIsAlive == false ? 1 : 0);
        if (deceased == 2 || f.GrewUpInStateCare == true)
        {
            parts.Add((deceased == 2 ? "anne ve baba vefat etmiş" : "devlet korumasında büyümüş", c.BothParentsDeceasedPoints));
        }
        else if (deceased == 1)
        {
            parts.Add(("anne veya babadan biri vefat etmiş", c.OneParentDeceasedPoints));
        }
        else if (f.ParentsRelationship is ParentsRelationship.Divorced or ParentsRelationship.Separated)
        {
            parts.Add(("anne-baba boşanmış/ayrı", c.ParentsSeparatedPoints));
        }
        if (f.HasDisabledFamilyMember == true)
        {
            parts.Add(("ailede engelli birey", c.DisabledFamilyMemberPoints));
        }
        return Summed("B", "Aile ve sosyal durum", parts, c.FamilyMax, "anne ve baba sağ ve birlikte");
    }

    private static ScoreCategory Housing(ScholarshipScoringConfig c, StudentInfoForm f)
    {
        var parts = new List<(string Text, int Points)>();
        if (f.FamilyHome == FamilyHome.Rented)
        {
            parts.Add(("ailesi kirada", c.FamilyRentPoints));
        }
        switch (f.Housing)
        {
            case StudentHousing.PrivateDormitory:
                parts.Add(("özel yurtta", c.PrivateHousingPoints));
                break;
            case StudentHousing.StudentHouse:
                parts.Add(("öğrenci evinde", c.PrivateHousingPoints));
                break;
            case StudentHousing.KykDormitory:
                parts.Add(("KYK yurdunda", c.KykDormitoryPoints));
                break;
            case StudentHousing.WithFamily:
                parts.Add(("ailesinin yanında", c.WithFamilyPoints));
                break;
        }
        return Summed("C", "Barınma", parts, c.HousingMax, "barınma gideri yok");
    }

    private static ScoreCategory Siblings(ScholarshipScoringConfig c, StudentInfoForm f)
    {
        var university = Math.Min(f.SiblingsInUniversity * c.UniversitySiblingPoints, c.UniversitySiblingMax);
        var schoolCount = (f.SiblingsInHighSchool ?? 0) + (f.SiblingsInPrimarySchool ?? 0);
        var school = Math.Min(schoolCount * c.SchoolSiblingPoints, c.SchoolSiblingMax);
        var points = Math.Min(university + school, c.SiblingsMax);
        var detail = $"üniversitede {f.SiblingsInUniversity}, lise/ilköğretimde {schoolCount} kardeş";
        return new ScoreCategory("D", "Okuyan kardeş", points, c.SiblingsMax, detail);
    }

    private static ScoreCategory IncomeStatus(ScholarshipScoringConfig c, StudentInfoForm f, IReadOnlyList<StudentScholarship> scholarships)
    {
        // Tutan her koşulun puanı; en düşüğü alınır (en "iyi durumda" olduğunu gösteren koşul belirleyicidir)
        var options = new List<(string Text, int Points)>();
        if (f.Employment == StudentEmployment.FullTimeInsured) options.Add(("sigortalı tam zamanlı çalışıyor", c.FullTimePoints));
        if (f.Employment == StudentEmployment.PartTime) options.Add(("yarı zamanlı çalışıyor", c.PartTimePoints));
        if (scholarships.Any(s => !s.IsRepayable)) options.Add(("karşılıksız burs alıyor", c.GrantPoints));
        else if (scholarships.Count > 0) options.Add(("yalnızca geri ödemeli kredi alıyor", c.LoanOnlyPoints));
        if (options.Count == 0) options.Add(("burs/kredi almıyor ve çalışmıyor", c.NoIncomePoints));

        var chosen = options.MinBy(o => o.Points);
        return new ScoreCategory("E", "Öğrencinin geliri ve bursu", Math.Min(chosen.Points, c.IncomeStatusMax), c.IncomeStatusMax, chosen.Text);
    }

    private static ScoreCategory Gpa(ScholarshipScoringConfig c, ScoringInput input)
    {
        const string title = "GANO";
        if (input.ClassYear <= 1)
        {
            return new ScoreCategory("F", title, Math.Min(c.GpaHighPoints, c.GpaMax), c.GpaMax, "1. sınıf öğrencisi");
        }
        if (input.Gpa is not { } gpa)
        {
            return new ScoreCategory("F", title, 0, c.GpaMax, "GANO yok");
        }
        var points = gpa >= c.GpaHighMin ? c.GpaHighPoints
            : gpa >= c.GpaMidMin ? c.GpaMidPoints
            : gpa >= c.GpaLowMin ? c.GpaLowPoints
            : 0;
        return new ScoreCategory("F", title, Math.Min(points, c.GpaMax), c.GpaMax, $"GANO {gpa.ToString("0.00", CultureInfo.InvariantCulture)}");
    }

    /// <summary>Öncelikli gruplar (açıkça işaretlenir; ek puan alır). Kendisi %40 ve üzeri engelli öğrenci de dahildir.</summary>
    public static IReadOnlyList<string> PriorityGroups(StudentInfoForm f)
    {
        var groups = new List<string>();
        if (f.IsMartyrOrVeteranRelative == true) groups.Add("Şehit/gazi yakını");
        if (f.GrewUpInStateCare == true) groups.Add("Devlet korumasında büyümüş");
        if (f.HasReportedDisability == true && f.DisabilityPercentage >= 40) groups.Add("%40 ve üzeri engelli");
        if (f.IsNationalAthlete == true) groups.Add("Milli sporcu");
        if (f.IsDisasterVictim == true) groups.Add("Afetzede (son 1 yıl)");
        return groups;
    }

    /// <summary>Ön eleme uyarıları (öğrenci elenmez). Disiplin ve süre aşımı OBİS'ten, mülk/araç formdan.</summary>
    public static IReadOnlyList<string> PreScreeningWarnings(ScholarshipScoringConfig c, ScoringInput input)
    {
        var warnings = new List<string>();
        if (input.HasDisciplinaryPenalty) warnings.Add("Disiplin cezası var (OBİS)");
        if (input.ExceedsNormalDuration) warnings.Add("Normal öğrenim süresini aşmış (OBİS)");
        if (input.Form is { } f)
        {
            var ownsHome = f.FamilyHome is FamilyHome.Owned or FamilyHome.Mortgaged ? 1 : 0;
            var realEstate = f.RealEstateCount + ownsHome;
            if (realEstate >= c.RealEstateWarningCount) warnings.Add($"Ailenin {realEstate} gayrimenkulü var");
            if (f.VehicleCount >= c.VehicleWarningCount) warnings.Add($"Ailenin {f.VehicleCount} aracı var");
        }
        return warnings;
    }

    private static ScoreCategory Summed(string code, string title, List<(string Text, int Points)> parts, int max, string none) =>
        parts.Count == 0
            ? new ScoreCategory(code, title, 0, max, none)
            : new ScoreCategory(code, title, Math.Min(parts.Sum(p => p.Points), max), max, string.Join(", ", parts.Select(p => p.Text)));

    /// <summary>
    /// "%29'u", "%40'ı", "%29,5'i": iyelik eki sayının okunuşunun son kelimesine göre seçilir
    /// (dokuz → u, kırk → ı, beş → i, iki → si, altı → sı, üç → ü). Ondalıklı sayıda virgülden sonraki kısım okunur
    /// ("yirmi dokuz virgül beş" → i). Yüzde tek ondalıkla yazılır; dilim sınırına yakın değerler yanlış dilimde görünmesin.
    /// </summary>
    public static string PercentWithSuffix(decimal percent)
    {
        var text = percent.ToString("0.#", Turkish);
        var comma = text.IndexOf(',');
        var spoken = comma < 0 ? (int)Math.Abs(percent) : int.Parse(text[(comma + 1)..], CultureInfo.InvariantCulture);
        return $"%{text}'{IntegerSuffix(spoken)}";
    }

    private static string IntegerSuffix(int n)
    {
        string[] units = ["ı", "i", "si", "ü", "ü", "i", "sı", "si", "i", "u"];       // sıfır, bir, iki ... dokuz
        string[] tens = ["", "u", "si", "u", "ı", "si", "ı", "i", "i", "ı"];         // on, yirmi, otuz ... doksan
        return n == 0 ? units[0]
            : n % 10 != 0 ? units[n % 10]
            : n % 100 != 0 ? tens[n / 10 % 10]
            : n % 1000 != 0 ? "ü"                                                           // yüz
            : "i";                                                                          // bin
    }

    private static string Money(decimal amount) => $"{amount.ToString("N0", Turkish)} TL";
}
