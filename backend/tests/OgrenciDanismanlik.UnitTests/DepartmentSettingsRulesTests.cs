using OgrenciDanismanlik.Application.Settings;

namespace OgrenciDanismanlik.UnitTests;

/// <summary>Bölüm ayarları: GANO uyarı eşiği ve mezuniyet AKTS'si (5.9'da müfredattan buraya taşındı).</summary>
public class DepartmentSettingsRulesTests
{
    [Fact]
    public void Defaults_match_report()
    {
        Assert.Equal(new DepartmentSettingsValues(2.00m, 240), DepartmentSettingsRules.Defaults);
        Assert.Null(DepartmentSettingsRules.Validate(DepartmentSettingsRules.Defaults));
    }

    [Theory]
    [InlineData(0.01, 1)]
    [InlineData(4.00, 400)]
    [InlineData(2.50, 180)]
    public void Values_within_limits_are_accepted(double gpa, int ects)
    {
        Assert.Null(DepartmentSettingsRules.Validate(new DepartmentSettingsValues((decimal)gpa, ects)));
    }

    [Theory]
    [InlineData(0, 240)]
    [InlineData(4.01, 240)]
    [InlineData(2.005, 240)]    // en fazla iki ondalık
    [InlineData(2, 0)]
    [InlineData(2, 401)]
    public void Invalid_values_are_rejected(double gpa, int ects)
    {
        Assert.NotNull(DepartmentSettingsRules.Validate(new DepartmentSettingsValues((decimal)gpa, ects)));
    }
}
