namespace OgrenciDanismanlik.Application.Scholarships;

/// <summary>Puanlama ayarlarının doğrulaması (5.7). Hatalar alan bazında (JSON alan adı → Türkçe mesaj).</summary>
public static class ScholarshipScoringRules
{
    public const decimal MaxMinimumWage = 1_000_000m;
    public const int MaxPercent = 1000;

    public static Dictionary<string, string> Validate(ScholarshipScoringConfig c)
    {
        var errors = new Dictionary<string, string>();

        void Range(int value, int min, int max, string key, string label)
        {
            if (value < min || value > max)
            {
                errors[key] = $"{label} {min} ile {max} arasında olmalıdır.";
            }
        }

        // Kategori puanı kendi üst sınırını aşamaz
        void Points(int value, int categoryMax, string key, string label)
        {
            Range(value, 0, 100, key, label);
            if (!errors.ContainsKey(key) && value > categoryMax)
            {
                errors[key] = $"{label} kategorinin üst sınırını ({categoryMax}) aşamaz.";
            }
        }

        if (c.NetMinimumWage is { } wage && (wage <= 0 || wage > MaxMinimumWage))
        {
            errors["netMinimumWage"] = "Net asgari ücret 0'dan büyük ve en fazla 1.000.000 TL olmalıdır.";
        }
        Range(c.NeedThreshold, 0, 100, "needThreshold", "Yemek bursu eşiği");
        Range(c.PriorityBonus, 0, 100, "priorityBonus", "Öncelikli grup ek puanı");

        // Kategori üst sınırları
        Range(c.IncomeMax, 0, 100, "incomeMax", "Kişi başı gelir üst sınırı");
        Range(c.FamilyMax, 0, 100, "familyMax", "Aile durumu üst sınırı");
        Range(c.HousingMax, 0, 100, "housingMax", "Barınma üst sınırı");
        Range(c.SiblingsMax, 0, 100, "siblingsMax", "Okuyan kardeş üst sınırı");
        Range(c.IncomeStatusMax, 0, 100, "incomeStatusMax", "Öğrencinin geliri üst sınırı");
        Range(c.GpaMax, 0, 100, "gpaMax", "GANO üst sınırı");

        // A. Gelir dilimleri: yüzdeler artan sırada
        Range(c.IncomeBand1Percent, 1, MaxPercent, "incomeBand1Percent", "1. dilim yüzdesi");
        if (c.IncomeBand2Percent <= c.IncomeBand1Percent) errors["incomeBand2Percent"] = "2. dilim yüzdesi 1. dilimden büyük olmalıdır.";
        if (c.IncomeBand3Percent <= c.IncomeBand2Percent) errors["incomeBand3Percent"] = "3. dilim yüzdesi 2. dilimden büyük olmalıdır.";
        if (c.IncomeBand4Percent <= c.IncomeBand3Percent) errors["incomeBand4Percent"] = "4. dilim yüzdesi 3. dilimden büyük olmalıdır.";
        else Range(c.IncomeBand4Percent, 1, MaxPercent, "incomeBand4Percent", "4. dilim yüzdesi");
        Points(c.IncomeBand1Points, c.IncomeMax, "incomeBand1Points", "1. dilim puanı");
        Points(c.IncomeBand2Points, c.IncomeMax, "incomeBand2Points", "2. dilim puanı");
        Points(c.IncomeBand3Points, c.IncomeMax, "incomeBand3Points", "3. dilim puanı");
        Points(c.IncomeBand4Points, c.IncomeMax, "incomeBand4Points", "4. dilim puanı");
        Points(c.IncomeAbovePoints, c.IncomeMax, "incomeAbovePoints", "Son dilimin üstü puanı");

        // B. Aile
        Points(c.BothParentsDeceasedPoints, c.FamilyMax, "bothParentsDeceasedPoints", "İkisi de vefat puanı");
        Points(c.OneParentDeceasedPoints, c.FamilyMax, "oneParentDeceasedPoints", "Biri vefat puanı");
        Points(c.ParentsSeparatedPoints, c.FamilyMax, "parentsSeparatedPoints", "Boşanmış/ayrı puanı");
        Points(c.DisabledFamilyMemberPoints, c.FamilyMax, "disabledFamilyMemberPoints", "Ailede engelli birey puanı");

        // C. Barınma
        Points(c.FamilyRentPoints, c.HousingMax, "familyRentPoints", "Ailesi kirada puanı");
        Points(c.PrivateHousingPoints, c.HousingMax, "privateHousingPoints", "Özel yurt/öğrenci evi puanı");
        Points(c.KykDormitoryPoints, c.HousingMax, "kykDormitoryPoints", "KYK yurdu puanı");
        Points(c.WithFamilyPoints, c.HousingMax, "withFamilyPoints", "Ailesinin yanında puanı");

        // D. Kardeşler
        Points(c.UniversitySiblingPoints, c.UniversitySiblingMax, "universitySiblingPoints", "Üniversitedeki kardeş puanı");
        Points(c.UniversitySiblingMax, c.SiblingsMax, "universitySiblingMax", "Üniversitedeki kardeş üst sınırı");
        Points(c.SchoolSiblingPoints, c.SchoolSiblingMax, "schoolSiblingPoints", "Okuldaki kardeş puanı");
        Points(c.SchoolSiblingMax, c.SiblingsMax, "schoolSiblingMax", "Okuldaki kardeş üst sınırı");

        // E. Öğrencinin geliri
        Points(c.NoIncomePoints, c.IncomeStatusMax, "noIncomePoints", "Burs almıyor/çalışmıyor puanı");
        Points(c.LoanOnlyPoints, c.IncomeStatusMax, "loanOnlyPoints", "Yalnızca kredi puanı");
        Points(c.PartTimePoints, c.IncomeStatusMax, "partTimePoints", "Yarı zamanlı puanı");
        Points(c.GrantPoints, c.IncomeStatusMax, "grantPoints", "Karşılıksız burs puanı");
        Points(c.FullTimePoints, c.IncomeStatusMax, "fullTimePoints", "Tam zamanlı puanı");

        // F. GANO sınırları artan sırada, 0–4
        if (c.GpaLowMin < 0 || c.GpaLowMin > 4) errors["gpaLowMin"] = "GANO sınırı 0 ile 4 arasında olmalıdır.";
        if (c.GpaMidMin <= c.GpaLowMin) errors["gpaMidMin"] = "Orta GANO sınırı alt sınırdan büyük olmalıdır.";
        if (c.GpaHighMin <= c.GpaMidMin || c.GpaHighMin > 4) errors["gpaHighMin"] = "Üst GANO sınırı orta sınırdan büyük ve en fazla 4 olmalıdır.";
        Points(c.GpaHighPoints, c.GpaMax, "gpaHighPoints", "Yüksek GANO puanı");
        Points(c.GpaMidPoints, c.GpaMax, "gpaMidPoints", "Orta GANO puanı");
        Points(c.GpaLowPoints, c.GpaMax, "gpaLowPoints", "Düşük GANO puanı");

        // Ön eleme
        Range(c.RealEstateWarningCount, 1, 50, "realEstateWarningCount", "Gayrimenkul uyarı sayısı");
        Range(c.VehicleWarningCount, 1, 50, "vehicleWarningCount", "Araç uyarı sayısı");
        return errors;
    }
}
