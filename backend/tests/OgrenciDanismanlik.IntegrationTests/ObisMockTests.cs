using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Options;
using OgrenciDanismanlik.Application.Auth;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Obis;
using OgrenciDanismanlik.Domain.Enums;
using OgrenciDanismanlik.Infrastructure.Obis;
using OgrenciDanismanlik.Infrastructure.Obis.Fake;
using OgrenciDanismanlik.Infrastructure.Obis.Http;
using OgrenciDanismanlik.ObisMock;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>Sahte OBİS servisi bellekte çalıştırılır; veritabanı gerekmez.</summary>
public sealed class ObisMockFactory : WebApplicationFactory<ObisMockApp>
{
    public const string StaffPassword = "Personel-Sifre-1";
    public const string StudentPassword = "Ogrenci-Sifre-1";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ObisMock:PersonnelPassword", StaffPassword);
        builder.UseSetting("ObisMock:StudentPassword", StudentPassword);
    }
}

/// <summary>
/// Sahte OBİS servisi okulun test servisinin (https://tf.selcuk.edu.tr/testapi) sözleşmesini taklit eder;
/// uygulamanın bu servisten veri okuyan kaynağı (HttpObisDataSource) ve giriş doğrulayıcısı (HttpObisAuthenticator).
/// </summary>
public class ObisMockTests(ObisMockFactory factory) : IClassFixture<ObisMockFactory>
{
    private const string Department = FakeObisDataSource.DepartmentCode;
    private const string AdvisorSicil = "1001";                  // P1001: Dr. Öğr. Üyesi Ayşe Kaya
    private const string AdvisorEmail = "akaya@selcuk.edu.tr";   // adın ilk harfi + soyad
    private const string StudentEmail = $"{FakeObisDataSource.FixedStudentNumber}@ogr.selcuk.edu.tr";

    private static readonly string[] Statuses =
        [SelcukTestApi.StatusActive, SelcukTestApi.StatusGraduating, SelcukTestApi.StatusPassive, SelcukTestApi.StatusFrozen];

    [Fact]
    public async Task Unit_staff_is_sorted_by_title_then_name_and_includes_non_advisors()
    {
        var client = factory.CreateClient();

        var unit = await client.GetFromJsonAsync<JsonObject>($"/testapi/birim/{Department}/personel");
        Assert.Equal(Department, (string?)unit!["birimkod"]);
        Assert.Equal("Bilgisayar Mühendisliği Bölümü", (string?)unit["birim_adi"]);
        Assert.Equal("Teknoloji Fakültesi", (string?)unit["fakulte"]);

        var staff = unit["personel"]!.AsArray();
        Assert.Equal(staff.Count, (int)unit["personel_sayisi"]!);
        Assert.Contains(staff, p => (string?)p!["sicil"] == AdvisorSicil && (string?)p["unvan_ad_soyad"] == "Dr. Öğr. Üyesi Ayşe Kaya");
        Assert.Contains(staff, p => (string?)p!["unvan"] == "Arş. Gör.");              // danışman olmayan personel
        Assert.All(staff, p => Assert.Matches(@"^\d{1,10}$", (string?)p!["sicil"]));

        var keys = staff.Select(p => ((string)p!["unvan"]!, (string)p["ad_soyad"]!)).ToList();
        var sorted = keys.OrderBy(k => k.Item1, SelcukTestApi.TurkishComparer).ThenBy(k => k.Item2, SelcukTestApi.TurkishComparer).ToList();
        Assert.Equal(sorted, keys);

        var missing = await client.GetAsync("/testapi/birim/999999/personel");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal("999999 kodlu birim bulunamadı.", (string?)(await missing.Content.ReadFromJsonAsync<JsonObject>())!["detail"]);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await client.GetAsync("/testapi/birim/abc/personel")).StatusCode);
    }

    [Fact]
    public async Task Unit_list_contains_the_department()
    {
        var units = await factory.CreateClient().GetFromJsonAsync<JsonArray>("/testapi/birimler");
        Assert.Contains(units!, u => (string?)u!["birimkod"] == Department && (int)u["personel_sayisi"]! > 0);
    }

    [Fact]
    public async Task Advisor_students_are_sorted_by_number_with_test_api_fields()
    {
        var client = factory.CreateClient();

        var body = await client.GetFromJsonAsync<JsonObject>($"/testapi/danisman/{AdvisorSicil}/ogrenciler");
        Assert.Equal(AdvisorSicil, (string?)body!["danisman_sicil"]);
        Assert.Equal("Dr. Öğr. Üyesi Ayşe Kaya", (string?)body["danisman"]);

        var students = body["ogrenciler"]!.AsArray();
        Assert.Equal(students.Count, (int)body["ogrenci_sayisi"]!);
        var mehmet = students.Single(s => (string?)s!["ogrenci_no"] == FakeObisDataSource.FixedStudentNumber)!;
        Assert.Equal("Mehmet Yılmaz", (string?)mehmet["ad_soyad"]);
        Assert.Equal("Teknoloji Fakültesi", (string?)mehmet["fakulte"]);
        Assert.Equal("Bilgisayar Mühendisliği Bölümü", (string?)mehmet["bolum"]);
        Assert.Equal("T.C.", (string?)mehmet["uyruk"]);
        Assert.NotNull(mehmet["sinif"]);
        Assert.NotNull(mehmet["gano"]);
        Assert.NotNull(mehmet["mezun_olabilir"]);
        Assert.Null(mehmet["email"]);                       // servis e-posta vermez

        var numbers = students.Select(s => (string)s!["ogrenci_no"]!).ToList();
        Assert.Equal(numbers.OrderBy(n => n, StringComparer.Ordinal), numbers);
        Assert.All(students, s => Assert.Contains((string?)s!["ogrenim_durumu"], Statuses));
    }

    [Fact]
    public async Task Advisor_endpoint_returns_empty_list_for_staff_without_students_and_404_or_422_otherwise()
    {
        var client = factory.CreateClient();

        var assistant = await client.GetFromJsonAsync<JsonObject>("/testapi/danisman/1101/ogrenciler");
        Assert.Equal(0, (int)assistant!["ogrenci_sayisi"]!);
        Assert.Empty(assistant["ogrenciler"]!.AsArray());

        var missing = await client.GetAsync("/testapi/danisman/99999/ogrenciler");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal("99999 sicil numaralı danışman bulunamadı.", (string?)(await missing.Content.ReadFromJsonAsync<JsonObject>())!["detail"]);

        // Eski sahte siciller (harfli) servisin kuralına uymaz
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await client.GetAsync("/testapi/danisman/P1001/ogrenciler")).StatusCode);
    }

    [Fact]
    public async Task Student_detail_includes_advisor()
    {
        var client = factory.CreateClient();

        var student = await client.GetFromJsonAsync<JsonObject>($"/testapi/ogrenci/{FakeObisDataSource.FixedStudentNumber}");
        Assert.Equal(AdvisorSicil, (string?)student!["danisman_sicil"]);
        Assert.Equal("Dr. Öğr. Üyesi Ayşe Kaya", (string?)student["danisman"]);

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/testapi/ogrenci/000000000")).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await client.GetAsync("/testapi/ogrenci/12")).StatusCode);
    }

    [Fact]
    public async Task Health_reports_counts()
    {
        var health = await factory.CreateClient().GetFromJsonAsync<JsonObject>("/testapi/health");
        Assert.Equal("calisiyor", (string?)health!["durum"]);
        Assert.False((bool)health["api_anahtari_gerekli"]!);
        var counts = health["kayit_sayilari"]!.AsObject();
        Assert.Equal(1, (int)counts["birim"]!);
        Assert.True((int)counts["ogrenci"]! > 0);
        Assert.True((int)counts["hesap"]! >= (int)counts["personel"]!);
    }

    [Theory]
    [InlineData(AdvisorEmail, ObisMockFactory.StaffPassword, true)]
    [InlineData("AKAYA@selcuk.edu.tr", ObisMockFactory.StaffPassword, true)]       // e-posta büyük/küçük harf duyarsız
    [InlineData(StudentEmail, ObisMockFactory.StudentPassword, true)]
    [InlineData(StudentEmail, ObisMockFactory.StaffPassword, false)]               // öğrenci ve personel şifresi ayrı
    [InlineData(AdvisorEmail, "yanlis", false)]
    [InlineData("ayse.kaya@selcuk.edu.tr", ObisMockFactory.StaffPassword, false)]  // eski e-posta biçimi
    [InlineData("bilinmeyen@selcuk.edu.tr", ObisMockFactory.StaffPassword, false)]
    [InlineData("", ObisMockFactory.StaffPassword, false)]
    public async Task Account_verification_returns_only_true_or_false(string email, string password, bool expected)
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/testapi/hesap/dogrula", new { eposta = email, sifre = password });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonObject>();
        Assert.Equal(expected, (bool)body!["dogrulandi"]!);
        Assert.Equal(2, body.Count);                            // yalnızca eposta ve dogrulandi; rol veya kişi bilgisi dönmez
    }

    [Fact]
    public async Task Account_verification_requires_both_fields()
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/testapi/hesap/dogrula", new { eposta = AdvisorEmail });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task Passive_student_account_is_not_verified()
    {
        var passive = await PassiveStudentNumberAsync();
        var response = await factory.CreateClient().PostAsJsonAsync("/testapi/hesap/dogrula",
            new { eposta = $"{passive}@ogr.selcuk.edu.tr", sifre = ObisMockFactory.StudentPassword });
        Assert.False((bool)(await response.Content.ReadFromJsonAsync<JsonObject>())!["dogrulandi"]!);
    }

    [Fact]
    public async Task Api_key_is_required_when_configured()
    {
        using var secured = factory.WithWebHostBuilder(b => b.UseSetting("ObisMock:ApiKey", "gizli-anahtar"));
        var client = secured.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync($"/testapi/birim/{Department}/personel")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/testapi/health")).StatusCode);

        client.DefaultRequestHeaders.Add(ObisMockApp.ApiKeyHeader, "gizli-anahtar");
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/testapi/birim/{Department}/personel")).StatusCode);
    }

    [Fact]
    public async Task Http_source_builds_a_valid_snapshot_from_the_test_api_contract()
    {
        var snapshot = await Source(factory.CreateClient(), Department).GetSnapshotAsync();
        var fake = FakeObisDataSource.Generate(Today);

        Assert.Empty(ObisSnapshotValidator.Validate(snapshot, new ObisEmailDomains("selcuk.edu.tr", "ogr.selcuk.edu.tr")));

        var department = Assert.Single(snapshot.Departments);
        Assert.Equal("Bilgisayar Mühendisliği Bölümü", department.Name);
        Assert.Null(department.HeadStaffCode);                              // servis bölüm başkanını vermez

        // Personel: danışmanlar + danışmanlığı olmayanlar; e-posta kuraldan türetilir
        Assert.Equal(fake.Advisors.Count + 2, snapshot.Advisors.Count);
        var ayse = snapshot.Advisors.Single(a => a.StaffCode == AdvisorSicil);
        Assert.Equal(("Dr. Öğr. Üyesi", "Ayşe", "Kaya", AdvisorEmail), (ayse.Title, ayse.FirstName, ayse.LastName, ayse.Email));

        // Öğrenciler: yalnızca danışmanı olanlar; servisin vermediği alanlar boş/varsayılan
        Assert.Equal(fake.AdvisorAssignments.Count, snapshot.Students.Count);
        var mehmet = snapshot.Students.Single(s => s.StudentNumber == FakeObisDataSource.FixedStudentNumber);
        Assert.Equal(StudentEmail, mehmet.Email);
        Assert.Equal(StudentStatus.Active, mehmet.Status);
        Assert.Equal(0, mehmet.TotalEcts);
        Assert.Equal(HttpObisDataSource.EstimateEnrolledOn(mehmet.ClassYear, Today), mehmet.EnrolledOn);
        Assert.All(snapshot.Students, s => Assert.True(s.Gpa is null or > 0));

        Assert.Empty(snapshot.Terms);
        Assert.Empty(snapshot.TermResults);
        Assert.Contains(snapshot.AdvisorAssignments, a => a.StudentNumber == FakeObisDataSource.FixedStudentNumber && a.StaffCode == AdvisorSicil);
        Assert.Equal(snapshot.Students.Count, snapshot.AdvisorAssignments.Count);
    }

    [Fact]
    public async Task Http_source_fails_clearly_for_unknown_department_or_missing_configuration()
    {
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => Source(factory.CreateClient(), "999999").GetSnapshotAsync());
        Assert.Equal("Bölüm kodu OBİS'te bulunamadı: 999999.", ex.Message);

        ex = await Assert.ThrowsAsync<InvalidOperationException>(() => Source(factory.CreateClient()).GetSnapshotAsync());
        Assert.Contains("Obis:DepartmentCodes", ex.Message);
    }

    [Fact]
    public async Task Http_source_reports_wrong_api_key()
    {
        using var secured = factory.WithWebHostBuilder(b => b.UseSetting("ObisMock:ApiKey", "gizli-anahtar"));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => Source(secured.CreateClient(), Department).GetSnapshotAsync());
        Assert.Contains("servis anahtarı", ex.Message);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, "HTTP 500")]
    [InlineData(HttpStatusCode.TooManyRequests, "çok fazla istek")]
    [InlineData(null, "OBİS servisine ulaşılamadı")]
    public async Task Http_source_reports_server_errors_without_personal_data(HttpStatusCode? status, string expected)
    {
        var client = new HttpClient(new StubHandler(status)) { BaseAddress = new Uri("http://obis.test/testapi/") };

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => Source(client, Department).GetSnapshotAsync());
        Assert.Contains(expected, ex.Message);
    }

    [Theory]
    [InlineData(AdvisorEmail, ObisMockFactory.StaffPassword, true)]
    [InlineData(StudentEmail, ObisMockFactory.StudentPassword, true)]
    [InlineData(AdvisorEmail, "yanlis", false)]
    [InlineData("bilinmeyen@selcuk.edu.tr", ObisMockFactory.StaffPassword, false)]
    public async Task Http_authenticator_asks_the_mock_service(string email, string password, bool expected)
    {
        var authenticator = new HttpObisAuthenticator(factory.CreateClient().WithBase("/testapi/"));

        Assert.Equal(expected, await authenticator.VerifyAsync(email, password));
    }

    [Fact]
    public async Task Http_authenticator_asks_the_mock_service_for_extra_staff()
    {
        using var configured = factory.WithWebHostBuilder(b => b.UseSetting("ObisMock:ExtraStaffEmails:0", "sistem.yonetici@selcuk.edu.tr"));
        var authenticator = new HttpObisAuthenticator(configured.CreateClient().WithBase("/testapi/"));

        Assert.True(await authenticator.VerifyAsync("sistem.yonetici@selcuk.edu.tr", ObisMockFactory.StaffPassword));
    }

    [Fact]
    public async Task Http_authenticator_reports_unreachable_service_and_wrong_key_separately_from_wrong_password()
    {
        using var secured = factory.WithWebHostBuilder(b => b.UseSetting("ObisMock:ApiKey", "gizli-anahtar"));
        var wrongKey = new HttpObisAuthenticator(secured.CreateClient().WithBase("/testapi/"));
        var down = new HttpObisAuthenticator(new HttpClient(new StubHandler(null)) { BaseAddress = new Uri("http://obis.test/testapi/") });
        var failing = new HttpObisAuthenticator(new HttpClient(new StubHandler(HttpStatusCode.InternalServerError)) { BaseAddress = new Uri("http://obis.test/testapi/") });

        var ex = await Assert.ThrowsAsync<ObisAuthenticationUnavailableException>(() => wrongKey.VerifyAsync(AdvisorEmail, ObisMockFactory.StaffPassword));
        Assert.Contains("servis anahtarı", ex.Message);
        await Assert.ThrowsAsync<ObisAuthenticationUnavailableException>(() => down.VerifyAsync("a@selcuk.edu.tr", "x"));
        await Assert.ThrowsAsync<ObisAuthenticationUnavailableException>(() => failing.VerifyAsync("a@selcuk.edu.tr", "x"));
    }

    [Theory]
    [InlineData("Ecrin Karaca", "ekaraca@selcuk.edu.tr")]          // okulun örneği
    [InlineData("Ayşe Kaya", "akaya@selcuk.edu.tr")]
    [InlineData("İsmail Çağrı Öztürk", "iozturk@selcuk.edu.tr")]   // iki adlı: ilk adın baş harfi
    [InlineData("Işıl Güneş", "igunes@selcuk.edu.tr")]
    [InlineData("Tekad", "")]                                      // soyadı yoksa türetilemez
    public void Staff_email_follows_the_test_api_rule(string fullName, string expected) =>
        Assert.Equal(expected, SelcukTestApi.StaffEmail(fullName, "selcuk.edu.tr"));

    [Theory]
    [InlineData("Aktif", StudentStatus.Active)]
    [InlineData("Mezuniyet Aşamasında", StudentStatus.Active)]
    [InlineData("Kayıt Dondurmuş", StudentStatus.Frozen)]
    [InlineData("Pasif", StudentStatus.Withdrawn)]
    [InlineData("Bilinmeyen", null)]
    public void Status_text_maps_to_application_status(string text, StudentStatus? expected) =>
        Assert.Equal(expected, SelcukTestApi.ParseStatus(text));

    [Theory]
    [InlineData("33001", "033001")]
    [InlineData("033001", "033001")]
    [InlineData("331100", "331100")]
    public void Unit_code_is_padded_to_six_digits(string input, string expected) =>
        Assert.Equal(expected, SelcukTestApi.NormalizeUnitCode(input));

    private static DateOnly Today => AppClock.Turkey(TimeProvider.System).Today;

    private async Task<string> PassiveStudentNumberAsync()
    {
        var client = factory.CreateClient();
        var unit = await client.GetFromJsonAsync<JsonObject>($"/testapi/birim/{Department}/personel");
        foreach (var sicil in unit!["personel"]!.AsArray().Select(p => (string)p!["sicil"]!))
        {
            var body = await client.GetFromJsonAsync<JsonObject>($"/testapi/danisman/{sicil}/ogrenciler");
            var passive = body!["ogrenciler"]!.AsArray().FirstOrDefault(s => (string?)s!["ogrenim_durumu"] == SelcukTestApi.StatusPassive);
            if (passive is not null)
            {
                return (string)passive["ogrenci_no"]!;
            }
        }
        throw new InvalidOperationException("Sahte veride pasif öğrenci yok.");
    }

    private static HttpObisDataSource Source(HttpClient client, params string[] codes)
    {
        if (client.BaseAddress is { } b && !b.AbsolutePath.StartsWith("/testapi", StringComparison.Ordinal))
        {
            client = client.WithBase("/testapi/");
        }
        var options = new ObisOptions { Source = "Http", DepartmentCodes = [.. codes] };
        options.Http.RequestDelayMilliseconds = 0;
        return new HttpObisDataSource(client, new StaticOptionsMonitor(options), AppClock.Turkey(TimeProvider.System));
    }

    private sealed class StaticOptionsMonitor(ObisOptions value) : IOptionsMonitor<ObisOptions>
    {
        public ObisOptions CurrentValue => value;
        public ObisOptions Get(string? name) => value;
        public IDisposable? OnChange(Action<ObisOptions, string?> listener) => null;
    }

    /// <summary>status null ise bağlantı hatası, değilse o durum kodunu döner.</summary>
    private sealed class StubHandler(HttpStatusCode? status) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            status is { } code
                ? Task.FromResult(new HttpResponseMessage(code))
                : throw new HttpRequestException("Bağlantı reddedildi (obis.test:80)");
    }
}

internal static class TestHttpClientExtensions
{
    /// <summary>Test sunucusunun istemcisini servis kök adresine (/testapi/) yönlendirir; uç yolları göreli verilir.</summary>
    public static HttpClient WithBase(this HttpClient client, string path)
    {
        client.BaseAddress = new Uri(client.BaseAddress!, path);
        return client;
    }
}
