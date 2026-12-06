using OgrenciDanismanlik.Application.InfoForms;
using OgrenciDanismanlik.Application.Students.Filters;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.UnitTests;

/// <summary>Özel filtre (8.3): koşulların ayrıştırılması, doğrulanması ve bellekte süzülen değerlerin karşılaştırılması.</summary>
public class StudentFilterCatalogTests
{
    private static StudentFilterCondition One(string raw)
    {
        var (conditions, error) = StudentFilterCatalog.Parse([raw]);
        Assert.Null(error);
        return Assert.Single(conditions);
    }

    private static string Error(params string[] raw)
    {
        var (conditions, error) = StudentFilterCatalog.Parse(raw);
        Assert.Empty(conditions);
        return Assert.IsType<string>(error);
    }

    [Fact]
    public void Parses_values_in_the_type_of_the_field()
    {
        Assert.Equal<object>([3.30m], One("gpa:gt:3.30").Values);
        Assert.Equal<object>([25], One("age:gte:25").Values);
        Assert.Equal<object>([new DateOnly(2024, 9, 1)], One("enrolledOn:lt:2024-09-01").Values);
        Assert.Equal<object>([true], One("ownsCar:eq:true").Values);
        Assert.Equal<object>([42, 6], One("birthProvince:in:42,6").Values);
        Assert.Equal<object>([BloodType.AbPositive, BloodType.ZeroNegative], One("bloodType:nin:AbPositive, ZeroNegative").Values);
        Assert.Equal<object>([InfoFormStatus.Draft], One("formStatus:in:Draft").Values);
        Assert.Equal<object>([10, 20], One("householdSize:between:10..20").Values);
    }

    [Fact]
    public void Keeps_the_operator_and_the_raw_text()
    {
        var condition = One("gpa:between:2.50..3.50");

        Assert.Equal("gpa", condition.Field);
        Assert.Equal(FilterOperator.Between, condition.Operator);
        Assert.Equal("gpa:between:2.50..3.50", condition.Raw);
        Assert.Empty(One("housing:empty").Values);
    }

    [Fact]
    public void Same_value_twice_and_single_value_range_are_accepted()
    {
        Assert.Equal<object>([42], One("birthProvince:in:42,42").Values);
        Assert.Equal<object>([3m, 3m], One("gpa:between:3..3").Values);
    }

    [Fact]
    public void Empty_input_means_no_condition()
    {
        var (conditions, error) = StudentFilterCatalog.Parse(["", "  "]);

        Assert.Null(error);
        Assert.Empty(conditions);
        Assert.Empty(StudentFilterCatalog.Parse(null).Conditions);
    }

    [Theory]
    [InlineData("foo:eq:1", "Bilinmeyen filtre alanı: 'foo'.")]
    [InlineData("gpa", "Koşul anlaşılamadı: 'gpa'. Biçim: alan:işlem:değer (ör. gpa:gt:3.30).")]
    [InlineData("gpa:like:3", "'GANO' için bu işlem kullanılamaz: 'like'.")]
    [InlineData("gpa:in:3", "'GANO' için bu işlem kullanılamaz: 'in'.")]
    [InlineData("gpa:gt:-1", "'GANO' 0 ile 4 arasında olmalıdır.")]
    [InlineData("gpa:gt:3.333", "'GANO' en fazla 2 ondalık basamaklı bir sayı olmalıdır (ör. 3.30).")]
    [InlineData("age:gt:25.5", "'Yaş' tam sayı olmalıdır.")]
    [InlineData("age:gt:14", "'Yaş' 15 ile 100 arasında olmalıdır.")]
    [InlineData("age:between:30..20", "'Yaş' için aralığın alt sınırı üst sınırdan büyük olamaz.")]
    [InlineData("age:between:30", "'Yaş' için aralığı alt..üst biçiminde girin (ör. 10..20).")]
    [InlineData("age:eq:", "'Yaş' için bir değer girin.")]
    [InlineData("housing:empty:x", "'Kaldığı yer' için \"cevaplanmamış\" koşulu değer almaz.")]
    [InlineData("ownsCar:eq:1", "'Araba' için değer true ya da false olmalıdır.")]
    [InlineData("bloodType:in:1", "'Kan grubu' için geçersiz seçenek: '1'.")]
    [InlineData("birthProvince:in:0", "'Doğum yeri (il)' için geçersiz seçenek: '0'.")]
    [InlineData("birthProvince:in:,", "'Doğum yeri (il)' için en az bir, en fazla 81 seçenek seçin.")]
    [InlineData("enrolledOn:gt:01.09.2024", "'Kayıt tarihi' için geçerli bir tarih girin (yyyy-AA-gg).")]
    public void Rejects_invalid_conditions_with_a_turkish_message(string raw, string message)
    {
        Assert.Equal(message, Error(raw));
    }

    [Fact]
    public void At_most_ten_conditions_and_one_invalid_rejects_all()
    {
        Assert.Equal("En fazla 10 özel koşul eklenebilir.", Error(Enumerable.Repeat("gpa:gte:0", 11).ToArray()));
        Assert.Null(StudentFilterCatalog.Parse(Enumerable.Repeat("gpa:gte:0", 10).ToArray()).Error);
        Assert.Equal("Bilinmeyen filtre alanı: 'x'.", Error("gpa:gte:0", "x:eq:1"));
    }

    [Theory]
    [InlineData("scholarshipScore:gte:60", 60, true)]
    [InlineData("scholarshipScore:gte:60", 59, false)]
    [InlineData("scholarshipScore:gt:60", 60, false)]
    [InlineData("scholarshipScore:lt:60", 59, true)]
    [InlineData("scholarshipScore:lte:60", 61, false)]
    [InlineData("scholarshipScore:eq:60", 60, true)]
    [InlineData("scholarshipScore:ne:60", 60, false)]
    [InlineData("formPercent:between:50..70", 70, true)]
    [InlineData("formPercent:between:50..70", 71, false)]
    public void Computed_values_are_compared_in_memory(string raw, int value, bool expected)
    {
        Assert.Equal(expected, StudentFilterCatalog.Matches(One(raw), value));
    }

    [Fact]
    public void Missing_computed_value_never_matches()
    {
        Assert.False(StudentFilterCatalog.Matches(One("scholarshipScore:ne:60"), null));
        Assert.False(StudentFilterCatalog.Matches(One("needsMealScholarship:eq:false"), null));
        Assert.True(StudentFilterCatalog.Matches(One("needsMealScholarship:eq:false"), false));
    }

    [Fact]
    public void Only_score_meal_and_percent_are_computed_in_memory()
    {
        var computed = StudentFilterCatalog.Catalog.Fields
            .Where(f => StudentFilterCatalog.ComputedOf(One(f.Type == FilterFieldType.Boolean ? $"{f.Key}:eq:true"
                : f.Type == FilterFieldType.Choice ? $"{f.Key}:{f.Operators[0]}:{f.Options![0].Value}"
                : f.Type == FilterFieldType.Date ? $"{f.Key}:eq:2024-01-01" : $"{f.Key}:eq:{f.Min}")) is not null)
            .Select(f => f.Key);

        Assert.Equal(["formPercent", "scholarshipScore", "needsMealScholarship"], computed);
    }

    [Fact]
    public void Catalog_keys_are_unique_and_every_field_has_a_group_and_operators()
    {
        var fields = StudentFilterCatalog.Catalog.Fields;

        Assert.Equal(fields.Count, fields.Select(f => f.Key).Distinct().Count());
        Assert.All(fields, f =>
        {
            Assert.False(string.IsNullOrWhiteSpace(f.Group));
            Assert.NotEmpty(f.Operators);
            Assert.All(f.Operators, op => Assert.Contains(StudentFilterCatalog.Catalog.Operators, o => o.Key == op));
            if (f.Type is FilterFieldType.Choice or FilterFieldType.Boolean) Assert.NotEmpty(f.Options!);
            if (f.Type == FilterFieldType.Number) Assert.True(f.Min <= f.Max);
        });
        Assert.All(fields.Where(f => f.IsObis), f => Assert.Equal("OBS", f.Group));
    }
}
