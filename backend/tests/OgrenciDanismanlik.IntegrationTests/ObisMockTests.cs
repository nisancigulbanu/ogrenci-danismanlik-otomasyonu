using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Options;
using OgrenciDanismanlik.Application.AdvisorAssignments;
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
/// Sahte OBİS servisi okulun öğrenci API'sinin (sürüm 2.1, https://tf.selcuk.edu.tr/testapi) sözleşmesini taklit eder;
/// uygulamanın bu servisten veri okuyan kaynağı (HttpObisDataSource) ve giriş doğrulayıcısı (HttpObisAuthenticator).
/// </summary>
public class ObisMockTests(ObisMockFactory factory) : IClassFixture<ObisMockFactory>
{
    private const string Department = FakeObisDataSource.DepartmentCode;
    private const string AdvisorEmail = "akaya@selcuk.edu.tr";   // P1001 Dr. Öğr. Üyesi Ayşe Kaya: adın ilk harfi + soyad
    private const string AdvisorKey = "akaya";                   // uygulamadaki anahtar: e-postanın "@" öncesi
    private const string StudentEmail = $"{FakeObisDataSource.FixedStudentNumber}@ogr.selcuk.edu.tr";

    [Fact]
    public async Task Unit_advisors_are_sorted_by_title_then_name_with_emails()
    {
        var client = factory.CreateClient();

        var unit = await client.GetFromJsonAsync<JsonObject>($"/testapi/birim/{Department}/danismanlar");
        Assert.Equal(Department, (string?)unit!["birimkod"]);
        Assert.Equal("Bilgisayar Mühendisliği", (string?)unit["bolum"]);
        Assert.Equal("Teknoloji Fakültesi", (string?)unit["fakulte"]);

        var advisors = unit["danismanlar"]!.AsArray();
        Assert.Equal(advisors.Count, (int)unit["danisman_sayisi"]!);
        Assert.Contains(advisors, a => (string?)a!["eposta"] == AdvisorEmail && (string?)a["unvan_ad_soyad"] == "Dr. Öğr. Üyesi Ayşe Kaya"
                                        && (int)a["ogrenci_sayisi"]! > 0);
        Assert.All(advisors, a => Assert.Null(a!["sicil"]));                      // servis sicil vermez

        var names = advisors.Select(a => SelcukTestApi.SplitTitledName((string)a!["unvan_ad_soyad"]!))
            .Select(n => (n.Title, $"{n.FirstName} {n.LastName}")).ToList();
        var sorted = names.OrderBy(k => k.Title, SelcukTestApi.TurkishComparer).ThenBy(k => k.Item2, SelcukTestApi.TurkishComparer).ToList();
        Assert.Equal(sorted, names);

        // Baştaki sıfır unutulursa 6 haneye tamamlanır; olmayan birim 404, kurala uymayan 422
        var missing = await client.GetAsync("/testapi/birim/999999/danismanlar");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal("999999 kodlu birim tanımlı değil.", (string?)(await missing.Content.ReadFromJsonAsync<JsonObject>())!["detail"]);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await client.GetAsync("/testapi/birim/abc/danismanlar")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/testapi/birimler")).StatusCode);   // eski uç kalktı
    }

    [Fact]
    public async Task Settings_list_departments_with_head_and_update_time()
    {
        var settings = await factory.CreateClient().GetFromJsonAsync<JsonObject>("/testapi/ayarlar");
        Assert.NotNull((string?)settings!["son_guncelleme"]);

        var department = Assert.Single(settings["bolumler"]!.AsArray())!;
        Assert.Equal(Department, (string?)department["birimkod"]);
        Assert.Equal("Bilgisayar Mühendisliği", (string?)department["bolum"]);
        Assert.StartsWith("Prof. Dr. ", (string?)department["bolum_baskani"]);
        Assert.EndsWith("@selcuk.edu.tr", (string?)department["bolum_baskani_eposta"]);
    }

    [Fact]
    public async Task Advisor_students_are_sorted_by_number_with_test_api_fields()
    {
        var client = factory.CreateClient();

        var body = await client.GetFromJsonAsync<JsonObject>($"/testapi/danisman/{AdvisorEmail.ToUpperInvariant()}");  // harf duyarsız
        Assert.Equal(AdvisorEmail, (string?)body!["eposta"]);
        Assert.Equal("Dr. Öğr. Üyesi Ayşe Kaya", (string?)body["unvan_ad_soyad"]);

        var students = body["ogrenciler"]!.AsArray();
        Assert.Equal(students.Count, (int)body["ogrenci_sayisi"]!);
        var mehmet = students.Single(s => (string?)s!["ogrenci_no"] == FakeObisDataSource.FixedStudentNumber)!;
        Assert.Equal(("Mehmet", "Yılmaz"), ((string?)mehmet["ad"], (string?)mehmet["soyad"]));
        Assert.Equal("Teknoloji Fakültesi", (string?)mehmet["fakulte"]);
        Assert.Equal(Department, (string?)mehmet["birimkod"]);
        Assert.Equal("Bilgisayar Mühendisliği", (string?)mehmet["bolum"]);
        Assert.Equal("OKUYOR", (string?)mehmet["ogrenim_durumu"]);
        Assert.Contains((string?)mehmet["ogretim_turu"], new[] { "NO", "İÖ" });
        Assert.Contains((string?)mehmet["cinsiyet"], new[] { "E", "K" });
        Assert.Contains((string?)mehmet["okul_turu"], new[] { "GOK", "MTOK" });
        Assert.Equal("TÜRKİYE CUMHURİYETİ", (string?)mehmet["uyruk"]);
        Assert.True((decimal)mehmet["akts"]! > 0);
        Assert.Null(mehmet["mezun_olabilir"]);              // 2.1'de kalktı
        Assert.Null(mehmet["email"]);                       // servis öğrenci e-postası vermez

        var numbers = students.Select(s => (string)s!["ogrenci_no"]!).ToList();
        Assert.Equal(numbers.OrderBy(n => n, StringComparer.Ordinal), numbers);
        Assert.All(students, s => Assert.NotNull(SelcukTestApi.ParseStatus((string?)s!["ogrenim_durumu"])));
    }

    [Fact]
    public async Task Advisor_endpoint_returns_404_or_422_otherwise()
    {
        var client = factory.CreateClient();

        var missing = await client.GetAsync("/testapi/danisman/yok@selcuk.edu.tr");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal("Bu e-posta adresiyle eşleştirilmiş danışman bulunamadı.",
            (string?)(await missing.Content.ReadFromJsonAsync<JsonObject>())!["detail"]);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await client.GetAsync("/testapi/danisman/ab")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/testapi/danisman/1001/ogrenciler")).StatusCode);  // eski uç
    }

    [Fact]
    public async Task Student_detail_includes_advisor()
    {
        var client = factory.CreateClient();

        var student = await client.GetFromJsonAsync<JsonObject>($"/testapi/ogrenci/{FakeObisDataSource.FixedStudentNumber}");
        Assert.Equal(AdvisorEmail, (string?)student!["danisman_eposta"]);
        Assert.Equal("Dr. Öğr. Üyesi Ayşe Kaya", (string?)student["danisman"]);
        Assert.Equal("Mehmet", (string?)student["ad"]);

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/testapi/ogrenci/000000000")).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await client.GetAsync("/testapi/ogrenci/12")).StatusCode);
    }

    [Fact]
    public async Task Health_reports_counts()
    {
        var health = await factory.CreateClient().GetFromJsonAsync<JsonObject>("/testapi/health");
        Assert.Equal("calisiyor", (string?)health!["durum"]);
        Assert.Equal(ObisMockApp.Version, (string?)health["surum"]);
        Assert.False((bool)health["api_anahtari_gerekli"]!);
        var counts = health["kayit_sayilari"]!.AsObject();
        Assert.Equal(1, (int)counts["bolum"]!);
        Assert.True((int)counts["ogrenci"]! > 0);
        Assert.True((int)counts["hesap"]! >= (int)counts["danisman"]!);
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
    public async Task Student_with_closed_account_is_not_verified()
    {
        var passive = await StudentNumberAsync(status => !SelcukTestApi.IsActiveAccount(status));
        var response = await factory.CreateClient().PostAsJsonAsync("/testapi/hesap/dogrula",
            new { eposta = $"{passive}@ogr.selcuk.edu.tr", sifre = ObisMockFactory.StudentPassword });
        Assert.False((bool)(await response.Content.ReadFromJsonAsync<JsonObject>())!["dogrulandi"]!);
    }

    [Fact]
    public async Task Api_key_is_required_when_configured()
    {
        using var secured = factory.WithWebHostBuilder(b => b.UseSetting("ObisMock:ApiKey", "gizli-anahtar"));
        var client = secured.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync($"/testapi/birim/{Department}/danismanlar")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/testapi/health")).StatusCode);

        client.DefaultRequestHeaders.Add(ObisMockApp.ApiKeyHeader, "gizli-anahtar");
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/testapi/birim/{Department}/danismanlar")).StatusCode);
    }

    [Fact]
    public async Task Http_source_builds_a_valid_snapshot_from_the_test_api_contract()
    {
        var snapshot = await Source(factory.CreateClient(), Department).GetSnapshotAsync();
        var fake = FakeObisDataSource.Generate(Today);

        Assert.Empty(ObisSnapshotValidator.Validate(snapshot, new ObisEmailDomains("selcuk.edu.tr", "ogr.selcuk.edu.tr")));

        // Bölüm adı ve başkanı "ayarlar" ucundan; başkanın anahtarı e-postasının "@" öncesi
        var department = Assert.Single(snapshot.Departments);
        Assert.Equal("Bilgisayar Mühendisliği", department.Name);
        var head = snapshot.Advisors.Single(a => a.StaffCode == department.HeadStaffCode);
        Assert.Equal("Prof. Dr.", head.Title);
        Assert.Equal($"{head.StaffCode}@selcuk.edu.tr", head.Email);

        // Danışmanlar: e-postayla tanınır, unvan "unvan ad soyad"dan ayrılır
        var ayse = snapshot.Advisors.Single(a => a.StaffCode == AdvisorKey);
        Assert.Equal(("Dr. Öğr. Üyesi", "Ayşe", "Kaya", AdvisorEmail), (ayse.Title, ayse.FirstName, ayse.LastName, ayse.Email));
        Assert.Equal(fake.AdvisorAssignments.Select(a => a.StaffCode).Distinct().Count(), snapshot.Advisors.Count);

        // Öğrenciler: yalnızca danışmanı olanlar; durum, AKTS ve öğretim türü artık servisten gelir
        Assert.Equal(fake.AdvisorAssignments.Count, snapshot.Students.Count);
        var byNumber = fake.Students.ToDictionary(s => s.StudentNumber);
        Assert.All(snapshot.Students, s =>
        {
            var original = byNumber[s.StudentNumber];
            Assert.Equal((original.FirstName, original.LastName), (s.FirstName, s.LastName));
            Assert.Equal(original.Status, s.Status);
            Assert.Equal(original.TotalEcts, s.TotalEcts);
            Assert.Equal(original.EducationType, s.EducationType);
            Assert.False(s.CanGraduate);                                     // servis "mezun olabilir" vermez
            Assert.True(s.Gpa is null or > 0);
        });
        var mehmet = snapshot.Students.Single(s => s.StudentNumber == FakeObisDataSource.FixedStudentNumber);
        Assert.Equal(StudentEmail, mehmet.Email);
        Assert.Equal(HttpObisDataSource.EstimateEnrolledOn(mehmet.ClassYear, Today), mehmet.EnrolledOn);

        Assert.Single(snapshot.Terms);
        Assert.Empty(snapshot.TermResults);
        Assert.Contains(snapshot.AdvisorAssignments, a => a.StudentNumber == FakeObisDataSource.FixedStudentNumber && a.StaffCode == AdvisorKey);
        // Kaydı sürenlerin aktif danışmanı; mezun / ayrılmışların son danışmanı kapalı dönem (Arşiv, Salı revizyonu madde 2)
        Assert.Equal(snapshot.Students.Count, snapshot.AdvisorAssignments.Count);
        var enrolled = snapshot.Students.Where(s => AdvisorAssignmentRules.IsEnrolledStatus(s.Status)).Select(s => s.StudentNumber).ToHashSet();
        Assert.All(snapshot.AdvisorAssignments, a => Assert.Equal(enrolled.Contains(a.StudentNumber), a.EndDate is null));
        Assert.Contains(snapshot.AdvisorAssignments, a => a.EndDate is not null);
    }

    [Fact]
    public async Task Http_source_lets_configuration_override_the_department_head()
    {
        var options = new ObisOptions { Source = "Http", DepartmentCodes = [Department], DepartmentHeads = { [Department] = AdvisorEmail } };
        options.Http.RequestDelayMilliseconds = 0;
        var configured = new HttpObisDataSource(factory.CreateClient().WithBase("/testapi/"), new StaticOptionsMonitor(options), AppClock.Turkey(TimeProvider.System));

        Assert.Equal(AdvisorKey, Assert.Single((await configured.GetSnapshotAsync()).Departments).HeadStaffCode);

        options.DepartmentHeads[Department] = "bilinmeyen@selcuk.edu.tr";
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => configured.GetSnapshotAsync());
        Assert.Contains("Obis:DepartmentHeads", ex.Message);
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
    [InlineData("Ecrin", "Karaca", "ekaraca@selcuk.edu.tr")]          // okulun örneği
    [InlineData("Ayşe", "Kaya", "akaya@selcuk.edu.tr")]
    [InlineData("İsmail Çağrı", "Öztürk", "iozturk@selcuk.edu.tr")]   // iki adlı: ilk adın baş harfi
    [InlineData("Işıl", "Güneş", "igunes@selcuk.edu.tr")]
    public void Mock_staff_email_follows_the_school_rule(string firstName, string lastName, string expected) =>
        Assert.Equal(expected, TestApiData.StaffEmail(firstName, lastName));

    [Theory]
    [InlineData("Doç. Dr. Ecrin Karaca", "Doç. Dr.", "Ecrin", "Karaca")]
    [InlineData("Dr. Öğr. Üyesi Damla Alkan", "Dr. Öğr. Üyesi", "Damla", "Alkan")]
    [InlineData("Prof. Dr. Ali Can Yılmaz", "Prof. Dr.", "Ali Can", "Yılmaz")]
    [InlineData("Öğr. Gör. Dr. Elif Uzun", "Öğr. Gör. Dr.", "Elif", "Uzun")]
    [InlineData("Arş. Gör. Zeynep Aydın", "Arş. Gör.", "Zeynep", "Aydın")]
    [InlineData("Ecrin Karaca", "", "Ecrin", "Karaca")]                // unvansız
    public void Titled_name_is_split_into_title_first_and_last_name(string text, string title, string first, string last) =>
        Assert.Equal((title, first, last), SelcukTestApi.SplitTitledName(text));

    [Theory]
    [InlineData("EKaraca@selcuk.edu.tr", "ekaraca")]
    [InlineData(" oekinci@selcuk.edu.tr ", "oekinci")]
    public void Staff_key_is_the_lowercase_part_before_the_at_sign(string email, string expected) =>
        Assert.Equal(expected, SelcukTestApi.StaffKey(email));

    [Theory]
    [InlineData("OKUYOR", StudentStatus.Active)]
    [InlineData("AKTİF-BEKLEMELİ", StudentStatus.Active)]
    [InlineData("okuyor", StudentStatus.Active)]                       // harf ve boşluk farkı önemsenmez
    [InlineData("KAYIT DONDURMA", StudentStatus.Frozen)]
    [InlineData("ERASMUS(GİDEN)", StudentStatus.Erasmus)]
    [InlineData("FARABİ(GİDEN)", StudentStatus.Farabi)]
    [InlineData("MEVLANA(GİDEN)", StudentStatus.Mevlana)]
    [InlineData("ÖĞRENCİLİK HAKKI YOK", StudentStatus.Withdrawn)]
    [InlineData("MEZUN", StudentStatus.Graduated)]
    [InlineData("YATAY GEÇİŞ(GİDEN)", StudentStatus.TransferredOut)]
    [InlineData("UZAKLAŞTIRMA", StudentStatus.DisciplinarySuspension)]
    [InlineData("Aktif", null)]                                        // 1.0 sürümünün değeri artık gelmez
    [InlineData("BİLİNMEYEN", null)]
    public void Status_text_maps_to_application_status(string text, StudentStatus? expected) =>
        Assert.Equal(expected, SelcukTestApi.ParseStatus(text));

    [Fact]
    public void Every_application_status_round_trips_through_the_service_text()
    {
        Assert.All(Enum.GetValues<StudentStatus>(), s => Assert.Equal(s, SelcukTestApi.ParseStatus(SelcukTestApi.FormatStatus(s))));
    }

    [Theory]
    [InlineData("NO", EducationType.Day)]
    [InlineData("İÖ", EducationType.Evening)]
    [InlineData("iö", EducationType.Evening)]
    [InlineData("XX", null)]
    public void Education_type_maps_to_application_value(string text, EducationType? expected) =>
        Assert.Equal(expected, SelcukTestApi.ParseEducationType(text));

    [Theory]
    [InlineData("33001", "033001")]
    [InlineData("033001", "033001")]
    [InlineData("331100", "331100")]
    public void Unit_code_is_padded_to_six_digits(string input, string expected) =>
        Assert.Equal(expected, SelcukTestApi.NormalizeUnitCode(input));

    private static DateOnly Today => AppClock.Turkey(TimeProvider.System).Today;

    private async Task<string> StudentNumberAsync(Func<StudentStatus, bool> predicate)
    {
        var client = factory.CreateClient();
        var unit = await client.GetFromJsonAsync<JsonObject>($"/testapi/birim/{Department}/danismanlar");
        foreach (var email in unit!["danismanlar"]!.AsArray().Select(a => (string)a!["eposta"]!))
        {
            var body = await client.GetFromJsonAsync<JsonObject>($"/testapi/danisman/{email}");
            var match = body!["ogrenciler"]!.AsArray().FirstOrDefault(s => SelcukTestApi.ParseStatus((string?)s!["ogrenim_durumu"]) is { } st && predicate(st));
            if (match is not null)
            {
                return (string)match["ogrenci_no"]!;
            }
        }
        throw new InvalidOperationException("Sahte veride koşula uyan öğrenci yok.");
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
