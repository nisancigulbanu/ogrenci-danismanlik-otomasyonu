namespace OgrenciDanismanlik.Application.Scholarships;

/// <summary>
/// Burs (yemek bursu) puanlamasının tüm ayarları (5.7). Hocanın maddesi: her değer bölüm başkanının ayarlar ekranından
/// kod değiştirmeden güncellenebilir. Varsayılanlar hocanın gönderdiği "Genel Burs Değerlendirme Formu"dur; net asgari
/// ücret TL olarak kodda yazılmaz (bölüm başkanı girer, girilene kadar gelir kategorisi hesaplanmaz).
/// Gelir dilimleri yüzde (kişi başı gelir ÷ net asgari ücret) olarak tanımlıdır.
/// </summary>
public sealed record ScholarshipScoringConfig
{
    // ---- Genel ----
    /// <summary>Net asgari ücret (TL); boşsa A kategorisi ve toplam puan hesaplanmaz.</summary>
    public decimal? NetMinimumWage { get; init; }

    /// <summary>Toplam puanı bu değerin üstünde olan öğrenci "yemek bursu ihtiyacı var" işaretlenir.</summary>
    public int NeedThreshold { get; init; } = 60;

    /// <summary>Öncelikli gruplardan en az birine giren öğrenciye eklenen puan (toplam 100'de kesilir).</summary>
    public int PriorityBonus { get; init; } = 20;

    // ---- A. Kişi başı gelir ----
    /// <summary>Kişi başı gelir asgari ücretin %Band1'inden azsa Band1Points.</summary>
    public int IncomeBand1Percent { get; init; } = 25;
    public int IncomeBand1Points { get; init; } = 40;

    /// <summary>%Band1 – %Band2 (dahil) arası.</summary>
    public int IncomeBand2Percent { get; init; } = 40;
    public int IncomeBand2Points { get; init; } = 30;
    public int IncomeBand3Percent { get; init; } = 60;
    public int IncomeBand3Points { get; init; } = 20;
    public int IncomeBand4Percent { get; init; } = 80;
    public int IncomeBand4Points { get; init; } = 10;

    /// <summary>%Band4'ten fazlası.</summary>
    public int IncomeAbovePoints { get; init; }
    public int IncomeMax { get; init; } = 40;

    // ---- B. Aile ve sosyal durum (koşullar toplanır, FamilyMax'ta kesilir) ----
    /// <summary>Anne ve babanın ikisi de vefat etmiş ya da devlet korumasında/yetiştirme yurdunda büyümüş.</summary>
    public int BothParentsDeceasedPoints { get; init; } = 20;
    public int OneParentDeceasedPoints { get; init; } = 12;

    /// <summary>Anne-baba boşanmış ya da ayrı yaşıyor.</summary>
    public int ParentsSeparatedPoints { get; init; } = 8;

    /// <summary>Ailede %40 ve üzeri engelli ya da bakıma muhtaç hasta birey.</summary>
    public int DisabledFamilyMemberPoints { get; init; } = 8;
    public int FamilyMax { get; init; } = 20;

    // ---- C. Barınma (aile + öğrenci toplanır, HousingMax'ta kesilir) ----
    public int FamilyRentPoints { get; init; } = 6;

    /// <summary>Öğrenci özel yurtta ya da öğrenci evinde.</summary>
    public int PrivateHousingPoints { get; init; } = 9;
    public int KykDormitoryPoints { get; init; } = 5;
    public int WithFamilyPoints { get; init; }
    public int HousingMax { get; init; } = 15;

    // ---- D. Okuyan kardeş (toplam SiblingsMax'ta kesilir) ----
    public int UniversitySiblingPoints { get; init; } = 4;
    public int UniversitySiblingMax { get; init; } = 8;

    /// <summary>İlköğretim veya lisede okuyan her kardeş.</summary>
    public int SchoolSiblingPoints { get; init; } = 2;
    public int SchoolSiblingMax { get; init; } = 6;
    public int SiblingsMax { get; init; } = 10;

    // ---- E. Öğrencinin geliri ve bursu (birden fazla koşul varsa en düşüğü) ----
    /// <summary>Hiç burs/kredi almıyor ve çalışmıyor.</summary>
    public int NoIncomePoints { get; init; } = 10;

    /// <summary>Yalnızca geri ödemeli kredi (KYK öğrenim kredisi vb.) alıyor.</summary>
    public int LoanOnlyPoints { get; init; } = 7;
    public int PartTimePoints { get; init; } = 5;

    /// <summary>KYK bursu ya da başka kurumdan karşılıksız burs alıyor.</summary>
    public int GrantPoints { get; init; } = 2;
    public int FullTimePoints { get; init; }
    public int IncomeStatusMax { get; init; } = 10;

    // ---- F. GANO (1. sınıf öğrencisi en yüksek dilimden puan alır) ----
    public decimal GpaHighMin { get; init; } = 3.00m;
    public int GpaHighPoints { get; init; } = 5;
    public decimal GpaMidMin { get; init; } = 2.50m;
    public int GpaMidPoints { get; init; } = 3;
    public decimal GpaLowMin { get; init; } = 2.00m;
    public int GpaLowPoints { get; init; } = 1;
    public int GpaMax { get; init; } = 5;

    // ---- Ön eleme uyarıları ----
    /// <summary>Ailenin gayrimenkul sayısı (oturulan kendi evi dahil) bu değere ulaşınca uyarı.</summary>
    public int RealEstateWarningCount { get; init; } = 2;
    public int VehicleWarningCount { get; init; } = 2;

    public static ScholarshipScoringConfig Defaults { get; } = new();
}
