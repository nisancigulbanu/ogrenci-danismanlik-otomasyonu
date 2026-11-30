using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Options;
using OgrenciDanismanlik.Application.Auth;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Obis;
using OgrenciDanismanlik.Infrastructure.Obis;
using OgrenciDanismanlik.Infrastructure.Obis.Fake;
using OgrenciDanismanlik.Infrastructure.Obis.Http;
using OgrenciDanismanlik.ObisMock;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>Sahte OBİS servisi bellekte çalıştırılır; veritabanı gerekmez.</summary>
public sealed class ObisMockFactory : WebApplicationFactory<ObisMockApp>
{
    public const string Password = "Test-Sifre-1";

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.UseSetting("ObisMock:Password", Password);
}

/// <summary>Sahte OBİS servisinin uçları ve uygulamanın bu servisten veri okuyan kaynağı (HttpObisDataSource).</summary>
public class ObisMockTests(ObisMockFactory factory) : IClassFixture<ObisMockFactory>
{
    private const string Department = FakeObisDataSource.DepartmentCode;

    [Fact]
    public async Task Department_endpoint_returns_head_and_unknown_code_is_404()
    {
        var client = factory.CreateClient();

        var department = await client.GetFromJsonAsync<JsonObject>($"/api/departments/{Department}");
        Assert.Equal("331100", (string?)department!["code"]);
        Assert.Equal(FakeObisDataSource.HeadStaffCode, (string?)department["headStaffCode"]);

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/departments/999999")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/departments/999999/advisors")).StatusCode);
    }

    [Fact]
    public async Task Advisors_by_department_and_students_by_advisor()
    {
        var client = factory.CreateClient();

        var advisors = await client.GetFromJsonAsync<JsonArray>($"/api/departments/{Department}/advisors");
        Assert.NotEmpty(advisors!);
        Assert.All(advisors!, a => Assert.EndsWith("@selcuk.edu.tr", (string?)a!["email"]));

        var students = await client.GetFromJsonAsync<JsonArray>($"/api/advisors/{FakeObisDataSource.FixedAdvisorStaffCode}/students");
        Assert.Contains(students!, s => (string?)s!["studentNumber"] == FakeObisDataSource.FixedStudentNumber);
        Assert.All(students!, s => Assert.NotNull(s!["advisorStartDate"]));

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/advisors/YOK/students")).StatusCode);
    }

    [Fact]
    public async Task Academic_status_uses_text_enums_and_unknown_student_is_404()
    {
        var client = factory.CreateClient();

        var status = await client.GetFromJsonAsync<JsonObject>($"/api/students/{FakeObisDataSource.FixedStudentNumber}/academic-status");
        Assert.Equal("Active", (string?)status!["status"]);
        Assert.Equal("Day", (string?)status["educationType"]);
        Assert.NotNull(status["gpa"]);
        Assert.NotNull(status["canGraduate"]);

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/students/000000000/academic-status")).StatusCode);
    }

    [Theory]
    [InlineData("ayse.kaya@selcuk.edu.tr", ObisMockFactory.Password, true)]
    [InlineData("AYSE.KAYA@selcuk.edu.tr", ObisMockFactory.Password, true)]          // e-posta büyük/küçük harf duyarsız
    [InlineData("220201034@ogr.selcuk.edu.tr", ObisMockFactory.Password, true)]
    [InlineData("ayse.kaya@selcuk.edu.tr", "yanlis", false)]
    [InlineData("bilinmeyen@selcuk.edu.tr", ObisMockFactory.Password, false)]
    [InlineData("", ObisMockFactory.Password, false)]
    [InlineData("ayse.kaya@selcuk.edu.tr", null, false)]
    public async Task Auth_verify_returns_only_true_or_false(string email, string? password, bool expected)
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/auth/verify", new { email, password });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonObject>();
        Assert.Equal(expected, (bool)body!["valid"]!);
        Assert.Single(body);                                    // rol veya kişi bilgisi dönmez
    }

    [Fact]
    public async Task Api_key_is_required_when_configured()
    {
        using var secured = factory.WithWebHostBuilder(b => b.UseSetting("ObisMock:ApiKey", "gizli-anahtar"));
        var client = secured.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync($"/api/departments/{Department}")).StatusCode);

        client.DefaultRequestHeaders.Add(ObisMockApp.ApiKeyHeader, "gizli-anahtar");
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/departments/{Department}")).StatusCode);
    }

    [Fact]
    public async Task Http_source_reads_the_same_data_as_the_in_process_fake_source()
    {
        var source = new HttpObisDataSource(factory.CreateClient(), Options(Department));

        var viaHttp = await source.GetSnapshotAsync();
        var inProcess = FakeObisDataSource.Generate(AppClock.Turkey(TimeProvider.System).Today);

        // İki yol aynı veriyi vermeli (sıra önemsiz); danışmanı atanmamış yeni kayıtlar da gelmeli
        Assert.Equal(Normalize(inProcess), Normalize(viaHttp));
        Assert.Empty(ObisSnapshotValidator.Validate(viaHttp, new ObisEmailDomains("selcuk.edu.tr", "ogr.selcuk.edu.tr")));
    }

    [Fact]
    public async Task Http_source_fails_clearly_for_unknown_department_or_missing_configuration()
    {
        var unknown = new HttpObisDataSource(factory.CreateClient(), Options("999999"));
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => unknown.GetSnapshotAsync());
        Assert.Equal("Bölüm kodu OBİS'te bulunamadı: 999999.", ex.Message);

        var none = new HttpObisDataSource(factory.CreateClient(), Options());
        ex = await Assert.ThrowsAsync<InvalidOperationException>(() => none.GetSnapshotAsync());
        Assert.Contains("Obis:DepartmentCodes", ex.Message);
    }

    [Fact]
    public async Task Http_source_reports_wrong_api_key()
    {
        using var secured = factory.WithWebHostBuilder(b => b.UseSetting("ObisMock:ApiKey", "gizli-anahtar"));
        var source = new HttpObisDataSource(secured.CreateClient(), Options(Department));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => source.GetSnapshotAsync());
        Assert.Contains("servis anahtarı", ex.Message);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, "HTTP 500")]
    [InlineData(null, "OBİS servisine ulaşılamadı")]
    public async Task Http_source_reports_server_errors_without_personal_data(HttpStatusCode? status, string expected)
    {
        var client = new HttpClient(new StubHandler(status)) { BaseAddress = new Uri("http://obis.test/") };
        var source = new HttpObisDataSource(client, Options(Department));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => source.GetSnapshotAsync());
        Assert.Contains(expected, ex.Message);
    }

    [Theory]
    [InlineData("ayse.kaya@selcuk.edu.tr", ObisMockFactory.Password, true)]
    [InlineData("sistem.yonetici@selcuk.edu.tr", ObisMockFactory.Password, true)]   // danışman olmayan personel (ExtraStaffEmails)
    [InlineData("ayse.kaya@selcuk.edu.tr", "yanlis", false)]
    [InlineData("bilinmeyen@selcuk.edu.tr", ObisMockFactory.Password, false)]
    public async Task Http_authenticator_asks_the_mock_service(string email, string password, bool expected)
    {
        var authenticator = new HttpObisAuthenticator(factory.CreateClient());

        Assert.Equal(expected, await authenticator.VerifyAsync(email, password));
    }

    [Fact]
    public async Task Http_authenticator_reports_unreachable_service_and_wrong_key_separately_from_wrong_password()
    {
        using var secured = factory.WithWebHostBuilder(b => b.UseSetting("ObisMock:ApiKey", "gizli-anahtar"));
        var wrongKey = new HttpObisAuthenticator(secured.CreateClient());
        var down = new HttpObisAuthenticator(new HttpClient(new StubHandler(null)) { BaseAddress = new Uri("http://obis.test/") });
        var failing = new HttpObisAuthenticator(new HttpClient(new StubHandler(HttpStatusCode.InternalServerError)) { BaseAddress = new Uri("http://obis.test/") });

        var ex = await Assert.ThrowsAsync<ObisAuthenticationUnavailableException>(() => wrongKey.VerifyAsync("ayse.kaya@selcuk.edu.tr", ObisMockFactory.Password));
        Assert.Contains("servis anahtarı", ex.Message);
        await Assert.ThrowsAsync<ObisAuthenticationUnavailableException>(() => down.VerifyAsync("a@selcuk.edu.tr", "x"));
        await Assert.ThrowsAsync<ObisAuthenticationUnavailableException>(() => failing.VerifyAsync("a@selcuk.edu.tr", "x"));
    }

    private static IOptionsMonitor<ObisOptions> Options(params string[] codes) =>
        new StaticOptionsMonitor(new ObisOptions { Source = "Http", DepartmentCodes = [.. codes] });

    /// <summary>Karşılaştırma için her listeyi doğal anahtarına göre sıralayıp JSON'a çevirir.</summary>
    private static string Normalize(ObisSnapshot s) => JsonSerializer.Serialize(new
    {
        Departments = s.Departments.OrderBy(d => d.Code, StringComparer.Ordinal),
        Advisors = s.Advisors.OrderBy(a => a.StaffCode, StringComparer.Ordinal),
        Students = s.Students.OrderBy(x => x.StudentNumber, StringComparer.Ordinal),
        Terms = s.Terms.OrderBy(t => t.StartDate),
        Courses = s.Courses.OrderBy(c => c.Code, StringComparer.Ordinal),
        TermResults = s.TermResults.OrderBy(r => r.StudentNumber, StringComparer.Ordinal).ThenBy(r => r.AcademicYear).ThenBy(r => r.Season),
        Enrollments = s.Enrollments.OrderBy(e => e.StudentNumber, StringComparer.Ordinal).ThenBy(e => e.AcademicYear)
            .ThenBy(e => e.Season).ThenBy(e => e.CourseCode, StringComparer.Ordinal),
        Assignments = s.AdvisorAssignments.OrderBy(a => a.StudentNumber, StringComparer.Ordinal)
    });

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
