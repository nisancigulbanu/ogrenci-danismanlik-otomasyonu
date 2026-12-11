using OgrenciDanismanlik.Application.Obis;

namespace OgrenciDanismanlik.UnitTests;

/// <summary>OBİS bağlantı ayarı kuralları (9.2): adres yalnızca izinli sunuculara, https; birim kodları; sınırlar.</summary>
public class ObisConnectionRulesTests
{
    private static readonly string[] Allowed = ["tf.selcuk.edu.tr", "localhost"];

    [Theory]
    [InlineData("https://tf.selcuk.edu.tr/api")]
    [InlineData("https://tf.selcuk.edu.tr/testapi/")]
    [InlineData("https://TF.SELCUK.EDU.TR/api")]                 // sunucu adı harf duyarsız
    [InlineData("http://localhost:5250/testapi")]                // bu makinedeki geliştirme servisi http olabilir
    public void Allowed_https_address_is_valid(string url) => Assert.Null(ObisConnectionRules.ValidateBaseUrl(url, Allowed));

    [Theory]
    [InlineData("", "zorunlu")]
    [InlineData("tf.selcuk.edu.tr/api", "tam bir adres")]
    [InlineData("ftp://tf.selcuk.edu.tr/api", "tam bir adres")]
    [InlineData("http://tf.selcuk.edu.tr/api", "https")]          // şifreler düz metin gitmesin
    [InlineData("https://kotu.example.com/api", "izinli sunucular arasında değil")]
    [InlineData("https://tf.selcuk.edu.tr.kotu.com/api", "izinli sunucular arasında değil")]   // benzer ad
    [InlineData("https://kullanici:sifre@tf.selcuk.edu.tr/api", "kullanıcı adı")]
    [InlineData("https://tf.selcuk.edu.tr/api?x=1", "sorgu")]
    public void Invalid_address_is_rejected_with_reason(string url, string expected) =>
        Assert.Contains(expected, ObisConnectionRules.ValidateBaseUrl(url, Allowed));

    [Fact]
    public void Empty_allowed_list_rejects_every_address() =>
        Assert.Contains("İzinli sunucu listesi boş", ObisConnectionRules.ValidateBaseUrl("https://tf.selcuk.edu.tr/api", []));

    [Fact]
    public void Department_codes_are_trimmed_padded_and_deduplicated() =>
        Assert.Equal(["033001", "033002"], ObisConnectionRules.NormalizeDepartmentCodes([" 33001", "033001", "", "033002"]));

    [Fact]
    public void Valid_request_has_no_errors() =>
        Assert.Empty(ObisConnectionRules.Validate(Request(), Allowed));

    [Theory]
    [InlineData("departmentCodes", new string[0])]
    [InlineData("departmentCodes", new[] { "12A456" })]
    [InlineData("departmentCodes", new[] { "1234567" })]
    public void Invalid_department_codes_are_reported(string field, string[] codes) =>
        Assert.True(ObisConnectionRules.Validate(Request() with { DepartmentCodes = codes }, Allowed).ContainsKey(field));

    [Theory]
    [InlineData(-1, 30, "requestDelayMilliseconds")]
    [InlineData(5001, 30, "requestDelayMilliseconds")]
    [InlineData(0, 4, "timeoutSeconds")]
    [InlineData(0, 121, "timeoutSeconds")]
    public void Out_of_range_numbers_are_reported(int delay, int timeout, string field) =>
        Assert.True(ObisConnectionRules.Validate(Request() with { RequestDelayMilliseconds = delay, TimeoutSeconds = timeout }, Allowed)
            .ContainsKey(field));

    private static ObisConnectionRequest Request() =>
        new("https://tf.selcuk.edu.tr/api", null, false, ["033001"], 300, 30);
}
