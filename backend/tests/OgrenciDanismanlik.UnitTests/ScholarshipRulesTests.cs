using OgrenciDanismanlik.Application.InfoForms;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.UnitTests;

/// <summary>Burs satırı kuralları (5.5).</summary>
public class ScholarshipRulesTests
{
    [Theory]
    [InlineData(ScholarshipType.KykScholarship, false, "KYK Bursu")]
    [InlineData(ScholarshipType.KykLoan, true, "KYK Öğrenim Kredisi")]
    public void Kyk_rows_get_name_and_repayment_from_their_type(ScholarshipType type, bool repayable, string name)
    {
        // Öğrencinin gönderdiği kurum adı ve geri ödeme seçimi KYK satırında yok sayılır
        var row = ScholarshipRules.Create(1, new ScholarshipRequest(type, "Başka ad", 3000m, !repayable), DateTime.UtcNow);

        Assert.Null(row.InstitutionName);
        Assert.Equal(repayable, row.IsRepayable);
        Assert.Equal(name, ScholarshipRules.ToItem(row).Name);
    }

    [Fact]
    public void Other_rows_keep_the_trimmed_institution_name_and_students_choice()
    {
        var row = ScholarshipRules.Create(1, new ScholarshipRequest(ScholarshipType.Other, "  Vakıf  ", 500m, true), DateTime.UtcNow);

        Assert.Equal("Vakıf", row.InstitutionName);
        Assert.True(row.IsRepayable);
    }

    [Fact]
    public void Kyk_rows_do_not_need_institution_name_or_repayment_choice()
    {
        Assert.Empty(ScholarshipRules.Validate(new ScholarshipRequest(ScholarshipType.KykLoan, null, 3000m, null)));
    }

    [Theory]
    [InlineData(null, "Aylık tutar zorunludur.")]
    [InlineData(0, "Aylık tutar 0'dan büyük ve en fazla 1.000.000 TL olmalıdır.")]
    [InlineData(1000001, "Aylık tutar 0'dan büyük ve en fazla 1.000.000 TL olmalıdır.")]
    public void Amount_must_be_positive_and_reasonable(int? amount, string message)
    {
        var errors = ScholarshipRules.Validate(new ScholarshipRequest(ScholarshipType.KykScholarship, null, amount, null));

        Assert.Equal(message, errors["monthlyAmount"]);
    }

    [Fact]
    public void Type_is_required()
    {
        Assert.Equal(["type"], ScholarshipRules.Validate(new ScholarshipRequest(null, null, 100m, null)).Keys);
    }
}
