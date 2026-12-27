using System.Net;
using Microsoft.Extensions.Options;
using OgrenciDanismanlik.Application.Auth;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Obis;
using OgrenciDanismanlik.Domain.Enums;
using OgrenciDanismanlik.Infrastructure.Obis;
using OgrenciDanismanlik.Infrastructure.Obis.Http;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>Sahte OBİS servisi bellekte çalıştırılır; veritabanı gerekmez.</summary>
/// <summary>
/// Okulun öğrenci API'sinden (sürüm 2.1) veri okuyan kaynak (HttpObisDataSource) ve giriş doğrulayıcısı
/// (HttpObisAuthenticator). Okula istek gitmez; cevaplar <see cref="SchoolApiStub"/>'tan gelir.
/// </summary>
public class HttpObisClientTests
{
    [Fact]
    public async Task Source_builds_a_valid_snapshot_from_the_school_contract()
    {
        var api = new SchoolApiStub();
        var snapshot = await Source(api.Client(), "33001").GetSnapshotAsync();          // baştaki sıfır tamamlanır

        Assert.Empty(ObisSnapshotValidator.Validate(snapshot, new ObisEmailDomains("selcuk.edu.tr", "ogr.selcuk.edu.tr")));

        // Okul sunucusuna yük: ayarlar + birim + danışman başına bir istek
        Assert.Equal(["GET ayarlar", "GET birim/033001/danismanlar", "GET danisman/EKaraca@selcuk.edu.tr", "GET danisman/oekinci@selcuk.edu.tr"],
            api.Requests);

        // Bölüm adı ve başkanı "ayarlar" ucundan; kişinin anahtarı e-postasının "@" öncesi
        var department = Assert.Single(snapshot.Departments);
        Assert.Equal((SchoolApiStub.Department, "Bilgisayar Mühendisliği", "oekinci"), (department.Code, department.Name, department.HeadStaffCode));
        Assert.Equal(2, snapshot.Advisors.Count);
        var advisor = snapshot.Advisors.Single(a => a.StaffCode == "ekaraca");
        Assert.Equal(("Doç. Dr.", "Ecrin", "Karaca", SchoolApiStub.AdvisorEmail), (advisor.Title, advisor.FirstName, advisor.LastName, advisor.Email));

        Assert.Equal(12, snapshot.Students.Count);
        var elif = snapshot.Students.Single(s => s.StudentNumber == SchoolApiStub.StudentNumber);
        Assert.Equal(("Elif", "Yıldırım", 4, StudentStatus.Active, 3.12m), (elif.FirstName, elif.LastName, elif.ClassYear, elif.Status, elif.Gpa));
        Assert.Equal(198, elif.TotalEcts);                                              // kesirli AKTS aşağı yuvarlanır
        Assert.Equal($"{SchoolApiStub.StudentNumber}@ogr.selcuk.edu.tr", elif.Email);   // servis öğrenci e-postası vermez
        Assert.Equal(HttpObisDataSource.EstimateEnrolledOn(4, Today), elif.EnrolledOn);
        Assert.False(elif.CanGraduate);                                                 // servis "mezun olabilir" vermez

        Assert.Null(snapshot.Students.Single(s => s.StudentNumber == "263301904").Gpa); // 0.00: ortalama henüz yok
        Assert.Equal(EducationType.Evening, snapshot.Students.Single(s => s.StudentNumber == "243301902").EducationType);
        Assert.Equal(StudentStatus.Active, snapshot.Students.Single(s => s.StudentNumber == "253301903").Status);

        Assert.Single(snapshot.Terms);
        Assert.Empty(snapshot.TermResults);
        // Kaydı sürenlerin aktif danışmanı; ayrılmışların son danışmanı kapalı dönem (Arşiv, Salı revizyonu madde 2)
        Assert.Equal(snapshot.Students.Count, snapshot.AdvisorAssignments.Count);
        Assert.Equal("223301917", Assert.Single(snapshot.AdvisorAssignments, a => a.EndDate is not null).StudentNumber);
    }

    [Fact]
    public async Task Source_lets_configuration_override_the_department_head()
    {
        var options = new ObisOptions
        {
            Source = "Http", DepartmentCodes = [SchoolApiStub.Department],
            DepartmentHeads = { [SchoolApiStub.Department] = SchoolApiStub.AdvisorEmail }
        };
        options.Http.RequestDelayMilliseconds = 0;
        var configured = new HttpObisDataSource(new SchoolApiStub().Client(), new StaticOptionsMonitor(options), AppClock.Turkey(TimeProvider.System));

        Assert.Equal("ekaraca", Assert.Single((await configured.GetSnapshotAsync()).Departments).HeadStaffCode);

        options.DepartmentHeads[SchoolApiStub.Department] = "bilinmeyen@selcuk.edu.tr";
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => configured.GetSnapshotAsync());
        Assert.Contains("Obis:DepartmentHeads", ex.Message);
    }

    [Fact]
    public async Task Source_fails_clearly_for_unknown_department_or_missing_configuration()
    {
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => Source(new SchoolApiStub().Client(), "999999").GetSnapshotAsync());
        Assert.Equal("Bölüm kodu OBİS'te bulunamadı: 999999.", ex.Message);

        ex = await Assert.ThrowsAsync<InvalidOperationException>(() => Source(new SchoolApiStub().Client()).GetSnapshotAsync());
        Assert.Contains("Obis:DepartmentCodes", ex.Message);
    }

    [Fact]
    public async Task Source_reports_wrong_api_key()
    {
        var api = new SchoolApiStub { RequiredApiKey = "gizli-anahtar" };

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => Source(api.Client(), SchoolApiStub.Department).GetSnapshotAsync());
        Assert.Contains("servis anahtarı", ex.Message);
        Assert.Single(api.Requests);                                                    // ilk retten sonra istek sürmez
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, "HTTP 500")]
    [InlineData(HttpStatusCode.TooManyRequests, "çok fazla istek")]
    [InlineData(null, "OBİS servisine ulaşılamadı")]
    public async Task Source_reports_server_errors_without_personal_data(HttpStatusCode? status, string expected)
    {
        var client = new HttpClient(new StubHandler(status)) { BaseAddress = new Uri("http://obis.test/testapi/") };

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => Source(client, SchoolApiStub.Department).GetSnapshotAsync());
        Assert.Contains(expected, ex.Message);
    }

    [Theory]
    [InlineData(SchoolApiStub.AdvisorEmail, SchoolApiStub.Password, true)]
    [InlineData(SchoolApiStub.AdvisorEmail, "yanlis", false)]
    [InlineData("bilinmeyen@selcuk.edu.tr", SchoolApiStub.Password, false)]
    public async Task Authenticator_sends_the_credentials_in_the_body_and_returns_the_answer(string email, string password, bool expected)
    {
        var api = new SchoolApiStub();

        Assert.Equal(expected, await new HttpObisAuthenticator(api.Client()).VerifyAsync(email, password));
        Assert.Equal(["POST hesap/dogrula"], api.Requests);                             // şifre adres satırında değil
    }

    [Fact]
    public async Task Authenticator_reports_unreachable_service_and_wrong_key_separately_from_wrong_password()
    {
        var wrongKey = new HttpObisAuthenticator(new SchoolApiStub { RequiredApiKey = "gizli-anahtar" }.Client());
        var down = new HttpObisAuthenticator(new HttpClient(new StubHandler(null)) { BaseAddress = new Uri("http://obis.test/testapi/") });
        var failing = new HttpObisAuthenticator(new HttpClient(new StubHandler(HttpStatusCode.InternalServerError)) { BaseAddress = new Uri("http://obis.test/testapi/") });

        var ex = await Assert.ThrowsAsync<ObisAuthenticationUnavailableException>(() => wrongKey.VerifyAsync(SchoolApiStub.AdvisorEmail, SchoolApiStub.Password));
        Assert.Contains("servis anahtarı", ex.Message);
        await Assert.ThrowsAsync<ObisAuthenticationUnavailableException>(() => down.VerifyAsync("a@selcuk.edu.tr", "x"));
        await Assert.ThrowsAsync<ObisAuthenticationUnavailableException>(() => failing.VerifyAsync("a@selcuk.edu.tr", "x"));
    }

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

    private static HttpObisDataSource Source(HttpClient client, params string[] codes)
    {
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
