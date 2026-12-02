using System.Text;
using System.Text.RegularExpressions;
using OgrenciDanismanlik.Application.InfoForms;
using OgrenciDanismanlik.Domain.Enums;
using OgrenciDanismanlik.Infrastructure.Export;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>
/// Fakülte formu PDF'i (6.1): her içerikte üretilebilmeli ve basılı form gibi tek sayfa olmalı.
/// (Veritabanı gerektirmez; yazıcı Infrastructure'da olduğu için bu projede durur.)
/// </summary>
public class InfoFormPdfWriterTests
{
    private readonly InfoFormPdfWriter writer = new();

    [Fact]
    public void Full_form_with_photo_is_a_single_page_pdf()
    {
        var bytes = writer.Write(Data(InfoFormsApiTests.ValidFields(), photo: TinyPng()));

        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
        Assert.Equal(1, PageCount(bytes));
    }

    [Fact]
    public void Longest_allowed_texts_still_fit_on_one_page()
    {
        string Text(int length) => string.Concat(Enumerable.Repeat("Uzun metin ", length / 11 + 1))[..length];
        var parent = new ParentInfo(Text(InfoFormRules.NameMaxLength), "+90 (532) 123-45-67", Text(InfoFormRules.NameMaxLength), true,
            Text(InfoFormRules.NameMaxLength), 9_999_999m, EducationLevel.Postgraduate, true, null);
        var fields = InfoFormsApiTests.ValidFields() with
        {
            PersonalEmail = Text(60) + "@example.com",
            Nationality = Text(InfoFormRules.NationalityMaxLength),
            Housing = StudentHousing.Other,
            HousingOtherDescription = Text(InfoFormRules.ShortTextMaxLength),
            FamilyAddress = Text(InfoFormRules.AddressMaxLength),
            FamilyPhone = "+90 (332) 123-45-67",
            HighSchool = Text(InfoFormRules.ShortTextMaxLength),
            HasReportedDisability = true,
            DisabilityPercentage = 100,
            DisabilityDescription = Text(InfoFormRules.DescriptionMaxLength),
            HasChronicCondition = true,
            ChronicConditionDescription = Text(InfoFormRules.DescriptionMaxLength),
            Mother = parent,
            Father = parent,
            HasDisabledFamilyMember = true,
            DisabledFamilyMemberIsSibling = true,
            DisabledSiblingDescription = Text(InfoFormRules.DescriptionMaxLength),
            HouseholdMonthlyIncome = 9_999_999m
        };

        var bytes = writer.Write(Data(fields, photo: TinyPng()) with { GrantMonthlyTotal = 9_999_999m, LoanMonthlyTotal = 9_999_999m });

        Assert.Equal(1, PageCount(bytes));
    }

    [Fact]
    public void Empty_optional_fields_and_deceased_parents_render()
    {
        var deceased = new ParentInfo(null, null, null, null, null, null, null, false, null);
        var fields = InfoFormsApiTests.EmptyFields() with { Mother = deceased, Father = deceased };

        var bytes = writer.Write(Data(fields, photo: null) with { Gpa = null });

        Assert.Equal(1, PageCount(bytes));
    }

    private static InfoFormPdfData Data(InfoFormFields fields, byte[]? photo) => new(
        "Teknoloji Fakültesi", "Mehmet Yılmaz", "220201034", "Bilgisayar Mühendisliği", EducationType.Evening, 2.45m, fields,
        "Konya", "Ankara", new DateOnly(2026, 12, 2), 3000m, null, photo);

    private static int PageCount(byte[] pdf) =>
        Regex.Matches(Encoding.Latin1.GetString(pdf), @"/Type\s*/Page(?!s)").Count;

    /// <summary>1×1 piksellik PNG (fotoğraf yerine).</summary>
    private static byte[] TinyPng() => Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAIAAACQd1PeAAAADElEQVR4nGP4z8AAAAMBAQDJ/pLvAAAAAElFTkSuQmCC");
}
