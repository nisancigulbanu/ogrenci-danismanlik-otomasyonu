using OgrenciDanismanlik.Application.Scholarships;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.UnitTests;

/// <summary>Burs puanlaması (5.7): hocanın "Genel Burs Değerlendirme Formu" ve onaylı yorumlar (K-133).</summary>
public class ScholarshipScoringTests
{
    /// <summary>Örneklerde net asgari ücret 22.000 TL (gerçek değer değil; ayardan gelir).</summary>
    private static readonly ScholarshipScoringConfig Config = ScholarshipScoringConfig.Defaults with { NetMinimumWage = 22_000m };

    [Fact]
    public void Example_from_the_requirement_a_30_of_40_with_6500_per_person()
    {
        // 26.000 TL / 4 kişi = 6.500 TL → 22.000'in %29,5'i → %25–40 dilimi → 30 (hocanın örneği: "A: 30/40")
        var score = Calculate(Form() with { HouseholdMonthlyIncome = 26_000m, HouseholdSize = 4 });

        var a = Category(score, "A");
        Assert.Equal(30, a.Points);
        Assert.Equal(40, a.Max);
        Assert.Equal("kişi başı 6.500 TL, net asgari ücretin %29,5'i", a.Detail);
    }

    [Theory]
    [InlineData(5_400, 40)]      // %24,5 → %25'ten az
    [InlineData(5_500, 30)]      // %25 tam → %25–40
    [InlineData(8_800, 30)]      // %40 tam → %25–40
    [InlineData(8_801, 20)]
    [InlineData(13_200, 20)]     // %60
    [InlineData(17_600, 10)]     // %80
    [InlineData(17_601, 0)]      // %80'den fazla
    public void Income_bands_follow_the_minimum_wage_ratio(int perPerson, int expected)
    {
        var score = Calculate(Form() with { HouseholdMonthlyIncome = perPerson, HouseholdSize = 1 });

        Assert.Equal(expected, Category(score, "A").Points);
    }

    [Fact]
    public void Without_minimum_wage_total_is_not_calculated_but_other_categories_are()
    {
        var score = ScholarshipScoring.Calculate(ScholarshipScoringConfig.Defaults, Input(Form()));

        Assert.Null(score.Total);
        Assert.Null(score.NeedsMealScholarship);
        Assert.Contains("Net asgari ücret ayarlardan girilmeli", score.Reason);
        Assert.Null(Category(score, "A").Points);
        Assert.NotNull(Category(score, "C").Points);
    }

    [Fact]
    public void Without_form_nothing_is_calculated()
    {
        var score = ScholarshipScoring.Calculate(Config, Input(null));

        Assert.Null(score.Total);
        Assert.Empty(score.Categories);
        Assert.Contains("bilgi formunu henüz göndermedi", score.Reason);
    }

    [Theory]
    [InlineData(true, true, false, ParentsRelationship.Together, false, 0)]
    [InlineData(false, false, false, null, false, 20)]                       // ikisi de vefat
    [InlineData(true, false, true, null, false, 20)]                         // devlet korumasında büyümüş
    [InlineData(true, false, false, null, false, 12)]                        // biri vefat
    [InlineData(true, true, false, ParentsRelationship.Divorced, false, 8)]
    [InlineData(true, true, false, ParentsRelationship.Separated, true, 16)]  // ayrı + ailede engelli: toplanır
    [InlineData(true, false, false, null, true, 20)]                         // biri vefat 12 + engelli 8 = 20
    [InlineData(false, false, false, null, true, 20)]                        // 20 + 8 → üst sınır 20
    public void Family_conditions_add_up_to_the_category_maximum(
        bool motherAlive, bool fatherAlive, bool stateCare, ParentsRelationship? relationship, bool disabledMember, int expected)
    {
        var score = Calculate(Form() with
        {
            MotherIsAlive = motherAlive,
            FatherIsAlive = fatherAlive,
            GrewUpInStateCare = stateCare,
            ParentsRelationship = relationship,
            HasDisabledFamilyMember = disabledMember
        });

        Assert.Equal(expected, Category(score, "B").Points);
    }

    [Theory]
    [InlineData(FamilyHome.Rented, StudentHousing.PrivateDormitory, 15)]
    [InlineData(FamilyHome.Rented, StudentHousing.StudentHouse, 15)]
    [InlineData(FamilyHome.Rented, StudentHousing.KykDormitory, 11)]
    [InlineData(FamilyHome.Owned, StudentHousing.KykDormitory, 5)]
    [InlineData(FamilyHome.Rented, StudentHousing.WithFamily, 6)]
    [InlineData(FamilyHome.Owned, StudentHousing.WithFamily, 0)]
    [InlineData(FamilyHome.RentFree, StudentHousing.Other, 0)]
    public void Housing_adds_family_and_student_housing(FamilyHome familyHome, StudentHousing housing, int expected)
    {
        Assert.Equal(expected, Category(Calculate(Form() with { FamilyHome = familyHome, Housing = housing }), "C").Points);
    }

    [Theory]
    [InlineData(0, 0, 0, 0)]
    [InlineData(1, 0, 0, 4)]
    [InlineData(3, 0, 0, 8)]     // üniversitede en fazla 8
    [InlineData(0, 2, 2, 6)]     // lise/ilköğretimde en fazla 6
    [InlineData(2, 1, 1, 10)]    // 8 + 4 → toplam en fazla 10
    public void Siblings_have_per_group_and_total_limits(int university, int high, int primary, int expected)
    {
        var score = Calculate(Form() with
        {
            SiblingCount = university + high + primary,
            SiblingsInUniversity = university,
            SiblingsInHighSchool = high,
            SiblingsInPrimarySchool = primary
        });

        Assert.Equal(expected, Category(score, "D").Points);
    }

    [Fact]
    public void University_siblings_in_and_out_of_the_city_are_counted_together()
    {
        // Fakülte formu (6.1) üniversitedeki kardeşleri kent içi / kent dışı ayırır; puanlama toplamı kullanır
        var score = Calculate(Form() with { SiblingCount = 2, SiblingsInUniversity = 1, SiblingsInUniversityInCity = 1 });

        Assert.Equal(8, Category(score, "D").Points);
        Assert.Contains("üniversitede 2", Category(score, "D").Detail);
    }

    [Fact]
    public void Income_status_takes_the_lowest_matching_condition()
    {
        var grant = Scholarship(isRepayable: false);
        var loan = Scholarship(isRepayable: true);

        Assert.Equal(10, Category(Calculate(Form()), "E").Points);
        Assert.Equal(7, Category(Calculate(Form(), [loan]), "E").Points);
        Assert.Equal(5, Category(Calculate(Form() with { Employment = StudentEmployment.PartTime }), "E").Points);
        Assert.Equal(5, Category(Calculate(Form() with { Employment = StudentEmployment.PartTime }, [loan]), "E").Points);
        Assert.Equal(2, Category(Calculate(Form(), [loan, grant]), "E").Points);
        Assert.Equal(2, Category(Calculate(Form() with { Employment = StudentEmployment.PartTime }, [grant]), "E").Points);
        Assert.Equal(0, Category(Calculate(Form() with { Employment = StudentEmployment.FullTimeInsured }, [grant]), "E").Points);
    }

    [Theory]
    [InlineData(2, 3.10, 5)]
    [InlineData(2, 3.00, 5)]
    [InlineData(2, 2.99, 3)]
    [InlineData(2, 2.50, 3)]
    [InlineData(2, 2.00, 1)]
    [InlineData(2, 1.99, 0)]
    [InlineData(1, null, 5)]     // 1. sınıf yeni kayıt
    [InlineData(1, 1.20, 5)]
    [InlineData(3, null, 0)]
    public void Gpa_bands_and_first_year(int classYear, double? gpa, int expected)
    {
        var score = ScholarshipScoring.Calculate(Config, Input(Form()) with { ClassYear = classYear, Gpa = (decimal?)gpa });

        Assert.Equal(expected, Category(score, "F").Points);
    }

    [Fact]
    public void Priority_groups_get_the_bonus_and_total_is_capped_at_100()
    {
        // En zor durum: 40 + 20 + 15 + 10 + 10 + 5 = 100; ek puanla da 100'de kalır
        var form = Form() with
        {
            HouseholdMonthlyIncome = 0,
            MotherIsAlive = false,
            FatherIsAlive = false,
            ParentsRelationship = null,
            FamilyHome = FamilyHome.Rented,
            Housing = StudentHousing.PrivateDormitory,
            SiblingCount = 3,
            SiblingsInUniversity = 2,
            SiblingsInHighSchool = 1,
            IsMartyrOrVeteranRelative = true,
            IsDisasterVictim = true
        };

        var score = Calculate(form);

        Assert.Equal(100, score.Total);
        Assert.Equal(20, score.PriorityBonus);
        Assert.Equal(["Şehit/gazi yakını", "Afetzede (son 1 yıl)"], score.PriorityGroups);
    }

    [Fact]
    public void Student_with_40_percent_disability_is_a_priority_group()
    {
        Assert.Contains("%40 ve üzeri engelli",
            Calculate(Form() with { HasReportedDisability = true, DisabilityPercentage = 40 }).PriorityGroups);
        Assert.Empty(Calculate(Form() with { HasReportedDisability = true, DisabilityPercentage = 39 }).PriorityGroups);
    }

    [Fact]
    public void Needs_meal_scholarship_only_above_the_threshold()
    {
        // Varsayılan form: A 40 (gelir 0) + B 0 + C 5 (KYK) + D 0 + E 10 + F 5 = 60
        var atThreshold = Calculate(Form() with { HouseholdMonthlyIncome = 0 });
        Assert.Equal(60, atThreshold.Total);
        Assert.False(atThreshold.NeedsMealScholarship);           // eşit olmak yetmez, "üstünde" olmalı

        var above = Calculate(Form() with { HouseholdMonthlyIncome = 0, FamilyHome = FamilyHome.Rented });
        Assert.Equal(66, above.Total);
        Assert.True(above.NeedsMealScholarship);
    }

    [Fact]
    public void Settings_change_the_result_without_code_changes()
    {
        var form = Form() with { HouseholdMonthlyIncome = 0 };
        var custom = Config with { IncomeBand1Points = 35, IncomeMax = 35, KykDormitoryPoints = 7, NeedThreshold = 55 };

        var score = ScholarshipScoring.Calculate(custom, Input(form));

        Assert.Equal(35 + 7 + 10 + 5, score.Total);
        Assert.True(score.NeedsMealScholarship);
    }

    [Fact]
    public void Pre_screening_only_warns()
    {
        var form = Form() with { FamilyHome = FamilyHome.Owned, RealEstateCount = 1, VehicleCount = 2 };
        var score = ScholarshipScoring.Calculate(Config, Input(form) with { HasDisciplinaryPenalty = true, ExceedsNormalDuration = true });

        Assert.Equal(
            ["Disiplin cezası var (OBİS)", "Normal öğrenim süresini aşmış (OBİS)", "Ailenin 2 gayrimenkulü var", "Ailenin 2 aracı var"],
            score.Warnings);
        Assert.NotNull(score.Total);                              // elenmez
        Assert.Empty(Calculate(Form() with { FamilyHome = FamilyHome.Owned, RealEstateCount = 0, VehicleCount = 1 }).Warnings);
    }

    [Theory]
    [InlineData(29, "%29'u")]
    [InlineData(40, "%40'ı")]
    [InlineData(25, "%25'i")]
    [InlineData(32, "%32'si")]
    [InlineData(3, "%3'ü")]
    [InlineData(6, "%6'sı")]
    [InlineData(60, "%60'ı")]
    [InlineData(70, "%70'i")]
    [InlineData(100, "%100'ü")]
    [InlineData(0, "%0'ı")]
    [InlineData(29.5, "%29,5'i")]
    [InlineData(40.3, "%40,3'ü")]
    [InlineData(12.9, "%12,9'u")]
    public void Percent_gets_the_turkish_possessive_suffix(double percent, string expected)
    {
        Assert.Equal(expected, ScholarshipScoring.PercentWithSuffix((decimal)percent));
    }

    [Fact]
    public void Default_settings_are_valid_and_broken_ones_are_reported_per_field()
    {
        Assert.Empty(ScholarshipScoringRules.Validate(ScholarshipScoringConfig.Defaults));

        var errors = ScholarshipScoringRules.Validate(ScholarshipScoringConfig.Defaults with
        {
            NetMinimumWage = -1,
            IncomeBand2Percent = 20,           // 1. dilimden küçük
            FamilyRentPoints = 30,             // barınma üst sınırı 15
            GpaMidMin = 3.50m,                 // üst sınırdan büyük
            NeedThreshold = 101
        });

        Assert.Equal(["familyRentPoints", "gpaHighMin", "incomeBand2Percent", "needThreshold", "netMinimumWage"], errors.Keys.Order());
    }

    private static ScholarshipScore Calculate(StudentInfoForm form, IReadOnlyList<StudentScholarship>? scholarships = null) =>
        ScholarshipScoring.Calculate(Config, Input(form, scholarships));

    private static ScoringInput Input(StudentInfoForm? form, IReadOnlyList<StudentScholarship>? scholarships = null) =>
        new(1, 2, 3.20m, false, false, form, scholarships ?? []);

    private static ScoreCategory Category(ScholarshipScore score, string code) => score.Categories.Single(c => c.Code == code);

    private static StudentScholarship Scholarship(bool isRepayable) => new()
    {
        Type = ScholarshipType.Other, InstitutionName = "Vakıf", MonthlyAmount = 1000, IsRepayable = isRepayable
    };

    /// <summary>Nötr form: anne-baba sağ ve birlikte, ailenin kendi evi, öğrenci KYK yurdunda, kardeş yok, çalışmıyor.</summary>
    private static FormRecord Form() => new();

    /// <summary>"with" ile kolay değiştirilebilen form (StudentInfoForm bir sınıf olduğu için kayıt sarmalayıcı).</summary>
    private sealed record FormRecord
    {
        public decimal HouseholdMonthlyIncome { get; init; } = 100_000m;
        public int HouseholdSize { get; init; } = 4;
        public bool MotherIsAlive { get; init; } = true;
        public bool FatherIsAlive { get; init; } = true;
        public ParentsRelationship? ParentsRelationship { get; init; } = Domain.Enums.ParentsRelationship.Together;
        public bool GrewUpInStateCare { get; init; }
        public bool HasDisabledFamilyMember { get; init; }
        public FamilyHome FamilyHome { get; init; } = FamilyHome.Owned;
        public StudentHousing Housing { get; init; } = StudentHousing.KykDormitory;
        public int SiblingCount { get; init; }
        /// <summary>Kent dışı üniversitede okuyan kardeşler (testlerde "üniversitede" toplamı yerine geçer).</summary>
        public int SiblingsInUniversity { get; init; }
        public int SiblingsInUniversityInCity { get; init; }
        public int SiblingsInHighSchool { get; init; }
        public int SiblingsInPrimarySchool { get; init; }
        public StudentEmployment Employment { get; init; } = StudentEmployment.None;
        public bool IsMartyrOrVeteranRelative { get; init; }
        public bool IsDisasterVictim { get; init; }
        public bool HasReportedDisability { get; init; }
        public int? DisabilityPercentage { get; init; }
        public int RealEstateCount { get; init; }
        public int VehicleCount { get; init; }

        public static implicit operator StudentInfoForm(FormRecord r) => new()
        {
            HouseholdMonthlyIncome = r.HouseholdMonthlyIncome, HouseholdSize = r.HouseholdSize,
            MotherIsAlive = r.MotherIsAlive, FatherIsAlive = r.FatherIsAlive, ParentsRelationship = r.ParentsRelationship,
            GrewUpInStateCare = r.GrewUpInStateCare, HasDisabledFamilyMember = r.HasDisabledFamilyMember,
            FamilyHome = r.FamilyHome, Housing = r.Housing, SiblingCount = r.SiblingCount,
            SiblingsInUniversityOutOfCity = r.SiblingsInUniversity, SiblingsInUniversityInCity = r.SiblingsInUniversityInCity,
            SiblingsInHighSchool = r.SiblingsInHighSchool,
            SiblingsInPrimarySchool = r.SiblingsInPrimarySchool, Employment = r.Employment,
            IsMartyrOrVeteranRelative = r.IsMartyrOrVeteranRelative, IsDisasterVictim = r.IsDisasterVictim,
            HasReportedDisability = r.HasReportedDisability, DisabilityPercentage = r.DisabilityPercentage,
            RealEstateCount = r.RealEstateCount, VehicleCount = r.VehicleCount
        };
    }
}
