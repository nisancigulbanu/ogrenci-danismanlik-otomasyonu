using OgrenciDanismanlik.Application.InfoForms;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.UnitTests;

/// <summary>Öğrenci bilgi formu doğrulama ve kaydetme kuralları (5.4; fakülte formuyla aynı hâli 6.1).</summary>
public class InfoFormRulesTests
{
    private static readonly DateOnly Today = new(2026, 12, 1);

    [Fact]
    public void Valid_form_has_no_errors()
    {
        Assert.Empty(Validate(Valid()));
    }

    [Theory]
    [InlineData("10000000146", true)]
    [InlineData("12345678950", true)]
    [InlineData("12345678951", false)]   // 11. hane yanlış
    [InlineData("12345678940", false)]   // 10. hane yanlış
    [InlineData("02345678950", false)]   // 0 ile başlayamaz
    [InlineData("1234567895", false)]    // 10 hane
    [InlineData("1234567895a", false)]
    public void National_id_checks_length_and_check_digits(string value, bool valid)
    {
        Assert.Equal(valid, InfoFormRules.IsValidNationalId(value));
        Assert.Equal(valid, !Validate(Valid() with { NationalId = value }).ContainsKey("nationalId"));
    }

    [Fact]
    public void National_id_is_optional()
    {
        Assert.Empty(Validate(Valid() with { NationalId = null }));
    }

    [Fact]
    public void Parents_relationship_is_required_only_when_both_parents_are_alive()
    {
        Assert.Contains("parentsRelationship", Validate(Valid() with { ParentsRelationship = null }).Keys);

        var motherDeceased = Valid() with { ParentsRelationship = null, Mother = Deceased(2015) };
        Assert.Empty(Validate(motherDeceased));
    }

    [Theory]
    [InlineData(1899)]
    [InlineData(2027)]
    public void Death_year_must_be_between_1900_and_this_year(int year)
    {
        var form = Valid() with { Father = Deceased(year), ParentsRelationship = null };

        Assert.Equal(["father.deathYear"], Validate(form).Keys);
    }

    [Theory]
    [InlineData(null, "Engel oranı zorunludur.")]
    [InlineData(0, "Engel oranı 1 ile 100 arasında olmalıdır.")]
    [InlineData(101, "Engel oranı 1 ile 100 arasında olmalıdır.")]
    public void Disability_percentage_is_required_and_in_range_when_disability_is_reported(int? percentage, string message)
    {
        var errors = Validate(Valid() with { HasReportedDisability = true, DisabilityPercentage = percentage });

        Assert.Equal(message, errors["disabilityPercentage"]);
    }

    [Fact]
    public void Other_housing_needs_a_description()
    {
        Assert.Equal(["housingOtherDescription"], Validate(Valid() with { Housing = StudentHousing.Other }).Keys);
        Assert.Empty(Validate(Valid() with { Housing = StudentHousing.Other, HousingOtherDescription = "Akraba yanında" }));
    }

    [Fact]
    public void Disabled_family_member_must_say_who()
    {
        // Formdaki "YOK / ANNE / BABA / KARDEŞ": evet denince en az biri işaretlenmeli
        Assert.Equal(["hasDisabledFamilyMember"], Validate(Valid() with { HasDisabledFamilyMember = true }).Keys);
        Assert.Empty(Validate(Valid() with { HasDisabledFamilyMember = true, DisabledFamilyMemberIsFather = true }));
    }

    [Fact]
    public void Studying_siblings_cannot_exceed_sibling_count()
    {
        var form = Valid() with
        {
            SiblingCount = 3, SiblingsInPrimarySchool = 1, SiblingsInHighSchool = 1, SiblingsInUniversityInCity = 1,
            SiblingsInUniversityOutOfCity = 1
        };

        Assert.Equal(["siblingCount"], Validate(form).Keys);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(31)]
    public void Household_size_must_be_between_1_and_30(int size)
    {
        Assert.Equal(["householdSize"], Validate(Valid() with { HouseholdSize = size }).Keys);
    }

    [Theory]
    [InlineData("0532 123 45 67", true)]
    [InlineData("+90 (532) 123-45-67", true)]
    [InlineData("12345", false)]
    [InlineData("telefon numarası", false)]
    public void Phone_numbers_are_checked(string phone, bool valid)
    {
        Assert.Equal(valid, !Validate(Valid() with { MobilePhone = phone }).ContainsKey("mobilePhone"));
        Assert.Equal(valid, !Validate(Valid() with { FamilyPhone = phone }).ContainsKey("familyPhone"));
    }

    [Fact]
    public void Declaration_must_be_accepted()
    {
        var errors = InfoFormRules.ValidateSubmit(new InfoFormRequest(Valid(), DeclarationAccepted: false), 0, Today);

        Assert.Equal(["declarationAccepted"], errors.Keys);
    }

    [Fact]
    public void Apply_cleans_texts_and_clears_fields_that_do_not_apply()
    {
        var form = new StudentInfoForm();

        InfoFormRules.Apply(form, Valid() with
        {
            NationalId = " 10000000146 ",
            HighSchool = "  Lise  ",
            Nationality = "  ",
            HousingOtherDescription = "yok sayılır",          // barınma "Diğer" değil
            HasUnreportedHealthIssue = false,
            UnreportedHealthIssueDescription = "yok sayılır",
            DisabledFamilyMemberIsMother = true,              // ailede engelli birey "yok"
            DisabledSiblingDescription = "yok sayılır",
            Employment = StudentEmployment.None,
            StudentMonthlyIncome = 1000m,
            RealEstateCount = null,
            OwnsCar = null,
            Mother = new ParentInfo(" Ayşe ", "0532 123 45 67", "Öğretmen", true, "Okul", 100m, EducationLevel.Primary, false, 2010)
        });

        Assert.Equal("10000000146", form.NationalId);
        Assert.Equal("Lise", form.HighSchool);
        Assert.Null(form.Nationality);
        Assert.Null(form.HousingOtherDescription);
        Assert.Null(form.UnreportedHealthIssueDescription);
        Assert.False(form.DisabledFamilyMemberIsMother);
        Assert.Null(form.DisabledSiblingDescription);
        Assert.Null(form.StudentMonthlyIncome);
        Assert.Null(form.RealEstateCount);         // 8.2: cevaplanmamış sayı 0'a çevrilmez (taslakta eksik görünür)
        Assert.False(form.OwnsCar);
        Assert.Equal("Ayşe", form.MotherFullName);
        Assert.Equal(2010, form.MotherDeathYear);
        Assert.Equal(EducationLevel.Primary, form.MotherEducation);   // vefat eden ebeveynin öğrenim durumu formda kalır
        Assert.Null(form.MotherPhone);
        Assert.Null(form.MotherOccupation);
        Assert.Null(form.MotherHasSocialSecurity);
        Assert.Null(form.MotherWorkplace);
        Assert.Null(form.MotherMonthlyIncome);
        Assert.Null(form.ParentsRelationship);     // anne vefat ettiği için birliktelik sorulmaz
    }

    [Fact]
    public void University_siblings_total_is_in_city_plus_out_of_city()
    {
        var form = new StudentInfoForm();

        InfoFormRules.Apply(form, Valid() with { SiblingCount = 3, SiblingsInUniversityInCity = 1, SiblingsInUniversityOutOfCity = 2, SiblingsInHighSchool = 0 });

        Assert.Equal(3, form.SiblingsInUniversity);
    }

    [Fact]
    public void Apply_and_to_fields_round_trip()
    {
        var form = new StudentInfoForm();
        var fields = Valid() with
        {
            HasDisabledFamilyMember = true, DisabledFamilyMemberIsSibling = true, DisabledSiblingDescription = "Kardeşim",
            Housing = StudentHousing.Other, HousingOtherDescription = "Akraba yanında"
        };

        InfoFormRules.Apply(form, fields);

        Assert.Equal(fields, InfoFormRules.ToFields(form));
    }

    // ---- Salı revizyonu, madde 1: ailenin yaşadığı ülke + şehir ----

    [Fact]
    public void Family_abroad_with_listed_city_is_valid_and_province_is_cleared()
    {
        var fields = Valid() with { FamilyCountryCode = "DE", FamilyCity = "Köln", FamilyProvinceCode = 6 };
        var form = new StudentInfoForm();

        Assert.Empty(Validate(fields));
        InfoFormRules.Apply(form, fields);

        Assert.Equal("DE", form.FamilyCountryCode);
        Assert.Equal("Köln", form.FamilyCity);
        Assert.Null(form.FamilyProvinceCode);
        Assert.Equal("Köln, Almanya", Countries.DescribeLocation(form.FamilyCountryCode, form.FamilyProvinceCode, form.FamilyCity));
    }

    [Fact]
    public void Family_city_must_be_from_the_country_list()
    {
        Assert.Equal(["familyCity"], Validate(Valid() with { FamilyCountryCode = "DE", FamilyCity = "Uydurma şehir" }).Keys);
        // Başka ülkenin şehri de kabul edilmez
        Assert.Equal(["familyCity"], Validate(Valid() with { FamilyCountryCode = "DE", FamilyCity = "Paris" }).Keys);
    }

    [Fact]
    public void Unknown_family_country_is_rejected()
    {
        Assert.Contains("familyCountryCode", Validate(Valid() with { FamilyCountryCode = "ZZ" }).Keys);
    }

    [Fact]
    public void Missing_country_is_treated_as_turkey_for_older_clients()
    {
        var form = new StudentInfoForm();

        InfoFormRules.Apply(form, Valid() with { FamilyCountryCode = null, FamilyCity = "Köln" });

        Assert.Equal("TR", form.FamilyCountryCode);
        Assert.Equal(6, form.FamilyProvinceCode);
        Assert.Null(form.FamilyCity);
        Assert.Equal("Ankara", Countries.DescribeLocation(form.FamilyCountryCode, form.FamilyProvinceCode, form.FamilyCity));
    }

    [Fact]
    public void Client_without_country_field_keeps_saved_abroad_location()
    {
        var form = new StudentInfoForm();
        InfoFormRules.Apply(form, Valid() with { FamilyCountryCode = "AZ", FamilyCity = "Bakü" });

        // Ülkeyi bilmeyen istemci bu alanı göndermez; ili de boş
        InfoFormRules.Apply(form, Valid() with { FamilyCountryCode = null, FamilyProvinceCode = null });

        Assert.Equal("AZ", form.FamilyCountryCode);
        Assert.Equal("Bakü", form.FamilyCity);
    }

    [Fact]
    public void Country_list_has_turkey_first_and_every_other_country_has_cities()
    {
        Assert.Equal("TR", Countries.All[0].Code);
        Assert.All(Countries.All.Skip(1), c => Assert.NotEmpty(c.Cities));
        Assert.Equal(Countries.All.Count, Countries.All.Select(c => c.Code).Distinct().Count());
        Assert.True(Countries.All.Count > 190);
    }

    private static Dictionary<string, string> Validate(InfoFormFields fields) =>
        InfoFormRules.ValidateSubmit(new InfoFormRequest(fields, DeclarationAccepted: true), 0, Today);

    // ---- 8.2: taslak ve gönderim ----

    [Fact]
    public void Empty_draft_has_no_format_errors()
    {
        Assert.Empty(InfoFormRules.ValidateFormat(InfoFormCompletion.EmptyFields, Today));
    }

    [Fact]
    public void Draft_still_checks_the_format_of_entered_values()
    {
        var draft = InfoFormCompletion.EmptyFields with { MobilePhone = "12345", SiblingCount = 0, SiblingsInHighSchool = 2 };

        Assert.Equal(["mobilePhone", "siblingCount"], InfoFormRules.ValidateFormat(draft, Today).Keys.Order());
    }

    [Fact]
    public void Submit_requires_every_required_field()
    {
        var errors = InfoFormRules.ValidateSubmit(new InfoFormRequest(InfoFormCompletion.EmptyFields, true), 0, Today);

        Assert.Equal(InfoFormCompletion.UnconditionalCount, errors.Count);
        Assert.Equal("Cep telefonu zorunludur.", errors["mobilePhone"]);
    }

    [Fact]
    public void Submit_needs_scholarship_rows_when_the_answer_is_yes()
    {
        var yes = Valid() with { ReceivesScholarship = true };

        Assert.Equal(["receivesScholarship"], Validate(yes).Keys);
        Assert.Empty(InfoFormRules.ValidateSubmit(new InfoFormRequest(yes, true), 1, Today));
    }

    [Fact]
    public void Scholarship_rows_with_a_no_answer_conflict_even_in_a_draft()
    {
        Assert.NotNull(InfoFormRules.ScholarshipConflict(Valid() with { ReceivesScholarship = false }, 1));
        Assert.Null(InfoFormRules.ScholarshipConflict(InfoFormCompletion.EmptyFields, 1));
    }

    [Fact]
    public void Apply_keeps_unanswered_questions_empty()
    {
        var form = new StudentInfoForm();

        InfoFormRules.Apply(form, InfoFormCompletion.EmptyFields);

        Assert.Null(form.HasReportedDisability);
        Assert.Null(form.MotherIsAlive);
        Assert.Null(form.RealEstateCount);
        Assert.Equal(0, form.SiblingsInUniversity);
    }

    private static ParentInfo Deceased(int year) => new(null, null, null, null, null, null, null, false, year);

    private static InfoFormFields Valid() => new(
        NationalId: "10000000146", BloodType: BloodType.ZeroPositive, MobilePhone: "0532 123 45 67", PersonalEmail: "ogrenci@example.com",
        BirthProvinceCode: 42, BirthDate: new DateOnly(2003, 5, 10), Nationality: "T.C.",
        Housing: StudentHousing.WithFamily, HousingOtherDescription: null,
        FamilyProvinceCode: 6, FamilyAddress: "Aile adresi", FamilyPhone: "0312 000 00 00", HighSchool: "Lise",
        HasReportedDisability: false, DisabilityPercentage: null, DisabilityDescription: null,
        HasChronicCondition: false, ChronicConditionDescription: null,
        IsMartyrOrVeteranRelative: false, GrewUpInStateCare: false,
        Mother: new ParentInfo("Ayşe", "0532 000 00 00", null, false, null, null, EducationLevel.Primary, true, null),
        Father: new ParentInfo("Ali", null, "Mühendis", true, "Fabrika", 40000m, EducationLevel.Bachelor, true, null),
        ParentsRelationship: ParentsRelationship.Together,
        HasDisabledFamilyMember: false, DisabledFamilyMemberIsMother: false, DisabledFamilyMemberIsFather: false,
        DisabledFamilyMemberIsSibling: false, DisabledSiblingDescription: null,
        HouseholdMonthlyIncome: 40000m, FamilyHome: FamilyHome.Owned,
        OwnsSummerHouse: false, OwnsShop: false, OwnsRentalHouse: false, OwnsCar: true,
        SiblingsInPrimarySchool: 0, SiblingsInHighSchool: 1, SiblingsInUniversityInCity: 0, SiblingsInUniversityOutOfCity: 0, SiblingCount: 1,
        ReceivesScholarship: false, Employment: StudentEmployment.PartTime, StudentMonthlyIncome: 8000m,
        HouseholdSize: 4, RealEstateCount: 0, VehicleCount: 1,
        HasUnreportedHealthIssue: false, UnreportedHealthIssueDescription: null, IsNationalAthlete: false, IsDisasterVictim: false,
        FamilyCountryCode: "TR", FamilyCity: null);
}
