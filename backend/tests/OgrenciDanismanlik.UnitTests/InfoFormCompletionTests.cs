using OgrenciDanismanlik.Application.InfoForms;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.UnitTests;

/// <summary>Bilgi formunun zorunlu alanları ve doluluk yüzdesi (8.2).</summary>
public class InfoFormCompletionTests
{
    private static readonly InfoFormFields Empty = InfoFormCompletion.EmptyFields;

    [Fact]
    public void Empty_form_is_zero_percent_with_every_unconditional_field_missing()
    {
        var result = InfoFormCompletion.Compute(Empty, 0);

        Assert.Equal(0, result.Percent);
        Assert.Equal(InfoFormCompletion.UnconditionalCount, result.Required);
        Assert.Equal(result.Required, result.Missing.Count);
        Assert.Equal(result.Missing.OrderBy(m => m.Step).Select(m => m.Key), result.Missing.Select(m => m.Key));
    }

    [Fact]
    public void Unconditional_list_matches_the_approved_list()
    {
        // Onaylı liste: 4 kimlik/iletişim + 7 adres/sağlık + 2 anne-baba + 8 aile + 8 burs değerlendirme (koşulsuz)
        Assert.Equal(29, InfoFormCompletion.UnconditionalCount);
    }

    [Fact]
    public void Complete_form_is_one_hundred_percent()
    {
        var result = InfoFormCompletion.Compute(Complete(), 0);

        Assert.Equal(100, result.Percent);
        Assert.True(result.IsComplete);
    }

    [Fact]
    public void Percent_rounds_down_so_one_hundred_means_complete()
    {
        var result = InfoFormCompletion.Compute(Complete() with { VehicleCount = null }, 0);

        Assert.Equal(96, result.Percent); // 28 / 29 = 96,5 → aşağı
        Assert.Equal([new MissingField("vehicleCount", "Araç sayısı", 5)], result.Missing);
    }

    [Fact]
    public void Conditional_fields_count_only_when_their_condition_applies()
    {
        var baseCount = InfoFormCompletion.Compute(Complete(), 0).Required;

        Assert.Equal(baseCount + 1, InfoFormCompletion.Compute(Complete() with { HasReportedDisability = true }, 0).Required);
        Assert.Equal(baseCount + 1, InfoFormCompletion.Compute(Complete() with { Housing = StudentHousing.Other }, 0).Required);
        Assert.Equal(baseCount + 1, InfoFormCompletion.Compute(Complete() with { Employment = StudentEmployment.PartTime }, 0).Required);
        // İki ebeveyn de hayatta değilse birliktelik sorulmaz
        Assert.Equal(baseCount - 1, InfoFormCompletion.Compute(Complete() with
        {
            Mother = new ParentInfo(null, null, null, null, null, null, null, false, 2010),
            ParentsRelationship = null
        }, 0).Required);
    }

    [Fact]
    public void Yes_to_scholarship_without_rows_is_missing()
    {
        var yes = Complete() with { ReceivesScholarship = true };

        Assert.Equal(["scholarships"], InfoFormCompletion.Compute(yes, 0).Missing.Select(m => m.Key));
        Assert.True(InfoFormCompletion.Compute(yes, 2).IsComplete);
    }

    [Fact]
    public void Disabled_family_member_must_say_who()
    {
        var who = Complete() with { HasDisabledFamilyMember = true };

        Assert.Equal(["disabledFamilyMemberWho"], InfoFormCompletion.Compute(who, 0).Missing.Select(m => m.Key));
        Assert.True(InfoFormCompletion.Compute(who with { DisabledFamilyMemberIsSibling = true }, 0).IsComplete);
    }

    [Fact]
    public void Status_follows_submitted_at()
    {
        Assert.Equal(InfoFormStatus.NotStarted, InfoFormCompletion.StatusOf(null));
        Assert.Equal(InfoFormStatus.Draft, InfoFormCompletion.StatusOf(new StudentInfoForm()));
        Assert.Equal(InfoFormStatus.Submitted, InfoFormCompletion.StatusOf(new StudentInfoForm { SubmittedAt = DateTime.UtcNow }));
    }

    [Fact]
    public void Optional_fields_do_not_affect_the_percent()
    {
        var withoutOptional = Complete() with { NationalId = null, BloodType = null, Nationality = null, Mother = Complete().Mother! with { FullName = null } };

        Assert.True(InfoFormCompletion.Compute(withoutOptional, 0).IsComplete);
    }

    [Fact]
    public void Family_abroad_needs_a_city_instead_of_a_province()
    {
        var abroad = Complete() with { FamilyCountryCode = "AZ", FamilyProvinceCode = null };

        Assert.Contains(InfoFormCompletion.Compute(abroad, 0).Missing, m => m.Key == "familyProvinceCode");
        Assert.True(InfoFormCompletion.Compute(abroad with { FamilyCity = "Bakü" }, 0).IsComplete);
    }

    private static InfoFormFields Complete() => Empty with
    {
        MobilePhone = "0532 123 45 67", PersonalEmail = "ogrenci@example.com", BirthDate = new DateOnly(2003, 5, 10),
        BirthProvinceCode = 42,
        Housing = StudentHousing.WithFamily, FamilyProvinceCode = 6, FamilyPhone = "0312 000 00 00",
        HasReportedDisability = false, HasChronicCondition = false, IsMartyrOrVeteranRelative = false, GrewUpInStateCare = false,
        Mother = new ParentInfo("Ayşe", null, null, null, null, null, null, true, null),
        Father = new ParentInfo(null, null, null, null, null, null, null, true, null),
        ParentsRelationship = ParentsRelationship.Together,
        HasDisabledFamilyMember = false, HouseholdMonthlyIncome = 30000m, FamilyHome = FamilyHome.Owned,
        SiblingsInPrimarySchool = 0, SiblingsInHighSchool = 0, SiblingsInUniversityInCity = 0, SiblingsInUniversityOutOfCity = 0,
        SiblingCount = 0,
        ReceivesScholarship = false, Employment = StudentEmployment.None, HouseholdSize = 3, RealEstateCount = 0, VehicleCount = 0,
        HasUnreportedHealthIssue = false, IsNationalAthlete = false, IsDisasterVictim = false
    };
}
