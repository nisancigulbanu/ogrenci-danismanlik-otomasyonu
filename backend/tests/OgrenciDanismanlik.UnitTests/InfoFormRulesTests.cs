using OgrenciDanismanlik.Application.InfoForms;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.UnitTests;

/// <summary>Öğrenci bilgi formu doğrulama ve kaydetme kuralları (5.4).</summary>
public class InfoFormRulesTests
{
    private static readonly DateOnly Today = new(2026, 12, 1);

    [Fact]
    public void Valid_form_has_no_errors()
    {
        Assert.Empty(Validate(Valid()));
    }

    [Fact]
    public void Parents_relationship_is_required_only_when_both_parents_are_alive()
    {
        Assert.Contains("parentsRelationship", Validate(Valid() with { ParentsRelationship = null }).Keys);

        var motherDeceased = Valid() with
        {
            ParentsRelationship = null,
            Mother = new ParentInfo(null, false, 2015, null, null, null, null, null)
        };
        Assert.Empty(Validate(motherDeceased));
    }

    [Theory]
    [InlineData(1899)]
    [InlineData(2027)]
    public void Death_year_must_be_between_1900_and_this_year(int year)
    {
        var form = Valid() with { Father = new ParentInfo(null, false, year, null, null, null, null, null) };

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
    public void Studying_siblings_cannot_exceed_sibling_count()
    {
        var form = Valid() with { SiblingCount = 2, SiblingsInUniversity = 1, SiblingsInHighSchool = 1, SiblingsInPrimarySchool = 1 };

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
    }

    [Fact]
    public void Declaration_must_be_accepted()
    {
        var errors = InfoFormRules.Validate(new InfoFormRequest(Valid(), DeclarationAccepted: false), Today);

        Assert.Equal(["declarationAccepted"], errors.Keys);
    }

    [Fact]
    public void Apply_cleans_texts_and_clears_fields_that_do_not_apply()
    {
        var form = new StudentInfoForm();

        InfoFormRules.Apply(form, Valid() with
        {
            HighSchool = "  Lise  ",
            ForeignLanguages = "  ",
            HasUnreportedHealthIssue = false,
            UnreportedHealthIssueDescription = "yok sayılır",
            Employment = StudentEmployment.None,
            StudentMonthlyIncome = 1000m,
            RealEstateCount = null,
            Mother = new ParentInfo(" Ayşe ", false, 2010, "0532 123 45 67", EducationLevel.Primary, EmploymentStatus.Working, "Öğretmen", 100m)
        });

        Assert.Equal("Lise", form.HighSchool);
        Assert.Null(form.ForeignLanguages);
        Assert.Null(form.UnreportedHealthIssueDescription);
        Assert.Null(form.StudentMonthlyIncome);
        Assert.Equal(0, form.RealEstateCount);
        Assert.Equal("Ayşe", form.MotherFullName);
        Assert.Null(form.MotherPhone);
        Assert.Null(form.MotherEmployment);
        Assert.Null(form.MotherOccupation);
        Assert.Null(form.MotherMonthlyIncome);
        Assert.Null(form.ParentsRelationship);     // anne vefat ettiği için birliktelik sorulmaz
    }

    [Fact]
    public void Apply_and_to_fields_round_trip()
    {
        var form = new StudentInfoForm();
        var fields = Valid();

        InfoFormRules.Apply(form, fields);

        Assert.Equal(fields, InfoFormRules.ToFields(form));
    }

    private static Dictionary<string, string> Validate(InfoFormFields fields) =>
        InfoFormRules.Validate(new InfoFormRequest(fields, DeclarationAccepted: true), Today);

    private static InfoFormFields Valid() => new(
        BirthDate: new DateOnly(2003, 5, 10), BirthProvinceCode: 42, Gender: Gender.Female, MaritalStatus: MaritalStatus.Single,
        BloodType: BloodType.ZeroPositive, MobilePhone: "0532 123 45 67", PersonalEmail: "ogrenci@example.com",
        Housing: StudentHousing.WithFamily, CurrentAddress: "Adres", HighSchool: "Lise", ForeignLanguages: "İngilizce B1", Hobbies: "Satranç",
        HasReportedDisability: false, DisabilityPercentage: null, DisabilityDescription: null,
        HasUnreportedHealthIssue: false, UnreportedHealthIssueDescription: null,
        HasChronicCondition: false, ChronicConditionDescription: null,
        IsMartyrOrVeteranRelative: false, GrewUpInStateCare: false, IsNationalAthlete: false, IsDisasterVictim: false,
        Mother: new ParentInfo("Ayşe", true, null, "0532 000 00 00", EducationLevel.Primary, EmploymentStatus.NotWorking, null, null),
        Father: new ParentInfo("Ali", true, null, null, EducationLevel.Bachelor, EmploymentStatus.Working, "Mühendis", 40000m),
        ParentsRelationship: ParentsRelationship.Together, FamilyProvinceCode: 6, FamilyAddress: "Aile adresi",
        HouseholdSize: 4, HouseholdMonthlyIncome: 40000m, FamilyHome: FamilyHome.Owned, RealEstateCount: 0, VehicleCount: 1,
        HasDisabledOrDependentFamilyMember: false, DisabledOrDependentFamilyMemberDescription: null,
        SiblingCount: 1, SiblingsInUniversity: 0, SiblingsInHighSchool: 1, SiblingsInPrimarySchool: 0,
        Employment: StudentEmployment.PartTime, StudentMonthlyIncome: 8000m, OtherNotes: null, ReceivesScholarship: false);
}
