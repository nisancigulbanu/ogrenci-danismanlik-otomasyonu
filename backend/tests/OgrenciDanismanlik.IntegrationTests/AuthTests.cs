using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.Auth;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Enums;
using OgrenciDanismanlik.Infrastructure.Identity;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>
/// Giriş: kurumsal e-posta + şifre, şifre OBİS'te doğrulanır (testlerde uygulama içi sahte doğrulama), uygulama şifre saklamaz.
/// Hesap ilk girişte açılır; roller yerel (OBİS'ten senkronize) veriden hesaplanır; bölüm başkanı rol değiştirebilir.
/// </summary>
[Collection(DatabaseCollection.Name)]
public class AuthTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    private const string Password = TestUsers.Password;
    private TestUsers.People _people = null!;

    public async Task InitializeAsync()
    {
        await fixture.ResetAsync();
        _people = await TestUsers.SeedPeopleAsync(fixture);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task First_login_creates_an_account_without_password_and_is_audited()
    {
        var auth = await LoginAsync(TestUsers.AdvisorEmail);

        Assert.False(string.IsNullOrEmpty(auth.AccessToken));
        Assert.False(string.IsNullOrEmpty(auth.RefreshToken));
        Assert.Equal([Roles.Advisor], auth.User.Roles);
        Assert.Equal([Roles.Advisor], auth.User.AvailableRoles);
        Assert.Equal(_people.AdvisorId, auth.User.AdvisorId);
        Assert.Equal(TestUsers.AdvisorEmail, auth.User.UserName);
        Assert.Equal("Dr. Öğr. Üyesi Ayşe Kaya", auth.User.DisplayName);
        Assert.True(auth.User.KvkkConsentRequired);                           // yeni hesap önce KVKK onayı verir

        // İkinci giriş aynı hesabı kullanır
        await LoginAsync(TestUsers.AdvisorEmail);
        await using var db = fixture.CreateContext();
        var user = await db.Users.SingleAsync();
        Assert.Null(user.PasswordHash);
        Assert.True(await db.AuditLogs.AnyAsync(l => l.Action == AuditActions.LoginSucceeded && l.UserId == user.Id));
    }

    [Fact]
    public async Task Existing_account_is_reused_by_its_obis_link_and_renamed_to_the_email()
    {
        // 5.2 öncesinde "ayse.kaya" kullanıcı adıyla açılmış hesap: KVKK onayı ve işlem kaydı korunmalı
        var old = await TestUsers.CreateAsync(fixture.Factory, "ayse.kaya", Roles.Advisor, advisorId: _people.AdvisorId);

        var auth = await LoginAsync(TestUsers.AdvisorEmail);

        Assert.Equal(old.Id, auth.User.Id);
        Assert.Equal(TestUsers.AdvisorEmail, auth.User.UserName);
        Assert.False(auth.User.KvkkConsentRequired);
    }

    [Fact]
    public async Task Student_logs_in_with_number_email()
    {
        var auth = await LoginAsync(TestUsers.StudentEmail);

        Assert.Equal([Roles.Student], auth.User.Roles);
        Assert.Equal(_people.StudentId, auth.User.StudentId);
        Assert.Null(auth.User.AdvisorId);
    }

    [Fact]
    public async Task Wrong_password_returns_401_with_turkish_message()
    {
        var response = await PostLoginAsync(TestUsers.AdvisorEmail, "Yanlis999");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains("E-posta veya şifre hatalı.", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("ayse.kaya@gmail.com")]                 // kurum dışı
    [InlineData("ayse.kaya")]                           // eski kullanıcı adı
    [InlineData("mehmet@ogr.selcuk.edu.tr")]            // öğrenci adresi numara olmalı
    [InlineData("ayse.kaya@x.selcuk.edu.tr")]           // alt alan adı
    [InlineData("")]
    public async Task Non_institutional_email_is_rejected_with_guidance(string email)
    {
        var response = await PostLoginAsync(email, Password);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Kurumsal e-posta", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Unknown_email_is_rejected_without_asking_obis()
    {
        var obis = new CountingAuthenticator(result: true);
        using var factory = WithAuthenticator(obis);

        var response = await factory.CreateClient().PostAsJsonAsync("/api/auth/login",
            new LoginRequest("baska.biri@selcuk.edu.tr", Password));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, obis.Calls);
        await using var db = fixture.CreateContext();
        Assert.False(await db.Users.AnyAsync());                              // hesap da açılmaz
    }

    [Fact]
    public async Task Obis_unavailable_returns_503_and_does_not_count_as_failed_attempt()
    {
        using var factory = WithAuthenticator(new CountingAuthenticator(result: null));

        var response = await factory.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest(TestUsers.AdvisorEmail, Password));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("ServiceUnavailable", await ReadProblemCodeAsync(response));
        Assert.Contains("ulaşılamıyor", await response.Content.ReadAsStringAsync());
        await using var db = fixture.CreateContext();
        Assert.Equal(0, (await db.Users.SingleAsync()).AccessFailedCount);
    }

    [Fact]
    public async Task Account_is_locked_after_five_failed_attempts()
    {
        for (var i = 0; i < AuthService.MaxFailedAttempts; i++)
        {
            await PostLoginAsync(TestUsers.AdvisorEmail, "Yanlis999");
        }

        // Doğru şifreyle bile kilitli; OBİS'e de sorulmaz
        var response = await PostLoginAsync(TestUsers.AdvisorEmail, Password);

        Assert.Equal(HttpStatusCode.Locked, response.StatusCode);
        await using var db = fixture.CreateContext();
        Assert.True(await db.AuditLogs.AnyAsync(l => l.Action == AuditActions.AccountLockedOut));
    }

    [Fact]
    public async Task No_password_is_ever_stored()
    {
        await LoginAsync(TestUsers.AdvisorEmail);
        await LoginAsync(TestUsers.StudentEmail);
        await LoginAsync(TestUsers.HeadEmail);
        await PostLoginAsync(TestUsers.AdvisorEmail, "Yanlis999");

        await using var db = fixture.CreateContext();
        Assert.Equal(3, await db.Users.CountAsync());
        Assert.False(await db.Users.AnyAsync(u => u.PasswordHash != null));
        Assert.False(await db.AuditLogs.AnyAsync(l => l.Details != null && (l.Details.Contains(Password) || l.Details.Contains("Yanlis999"))));
    }

    [Theory]
    [InlineData("POST", "/api/auth/change-password")]
    [InlineData("POST", "/api/admin/users/ayse.kaya/reset-password")]
    public async Task Password_management_endpoints_no_longer_exist(string method, string url)
    {
        var auth = await AcceptedLoginAsync(TestUsers.SystemAdminEmail);

        var response = await AuthorizedClient(auth.AccessToken).SendAsync(new HttpRequestMessage(new HttpMethod(method), url)
        {
            Content = JsonContent.Create(new { currentPassword = "x", newPassword = "y" })
        });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData(StudentStatus.Withdrawn, true, HttpStatusCode.Forbidden)]
    [InlineData(StudentStatus.TransferredOut, true, HttpStatusCode.Forbidden)]
    [InlineData(StudentStatus.Active, false, HttpStatusCode.Forbidden)]      // OBİS'ten kalkmış (pasif)
    [InlineData(StudentStatus.Graduated, true, HttpStatusCode.OK)]
    [InlineData(StudentStatus.Erasmus, true, HttpStatusCode.OK)]
    public async Task Students_who_left_the_department_cannot_log_in(StudentStatus status, bool isActive, HttpStatusCode expected)
    {
        await using (var db = fixture.CreateContext())
        {
            await db.Students.Where(s => s.Id == _people.StudentId)
                .ExecuteUpdateAsync(u => u.SetProperty(s => s.Status, status).SetProperty(s => s.IsActive, isActive));
        }

        var response = await PostLoginAsync(TestUsers.StudentEmail, Password);

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task System_admin_comes_from_the_configured_email_list()
    {
        var auth = await LoginAsync(TestUsers.SystemAdminEmail);

        Assert.Equal([Roles.SystemAdmin], auth.User.Roles);
        Assert.Null(auth.User.StudentId);
        Assert.Null(auth.User.AdvisorId);
    }

    [Fact]
    public async Task Department_head_starts_as_advisor_and_can_switch_to_department_admin()
    {
        var login = await AcceptedLoginAsync(TestUsers.HeadEmail);
        Assert.Equal([Roles.Advisor], login.User.Roles);
        Assert.Equal([Roles.Advisor, Roles.DepartmentAdmin], login.User.AvailableRoles);
        Assert.Equal(_people.HeadId, login.User.AdvisorId);
        Assert.Null(login.User.DepartmentId);

        var switched = await SwitchRoleAsync(login, Roles.DepartmentAdmin);

        Assert.Equal(HttpStatusCode.OK, switched.StatusCode);
        var admin = (await switched.Content.ReadFromJsonAsync<AuthResponse>(TestUsers.Json))!;
        Assert.Equal([Roles.DepartmentAdmin], admin.User.Roles);
        Assert.Equal(_people.DepartmentId, admin.User.DepartmentId);
        Assert.Null(admin.User.AdvisorId);
        // Bölüm başkanı görünümünde bölümün öğrenci listesi açılır
        var list = await AuthorizedClient(admin.AccessToken).GetAsync("/api/students");
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);

        // Yenileme seçilen rolü korur
        var refreshed = await RefreshAsync(admin.RefreshToken!);
        Assert.Equal([Roles.DepartmentAdmin], (await refreshed.Content.ReadFromJsonAsync<AuthResponse>(TestUsers.Json))!.User.Roles);
        // Rol değişiminden önceki refresh token iptal edildi (yeniden kullanılması tüm oturumları kapatır, o yüzden en sonda)
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(login.RefreshToken!)).StatusCode);

        await using var db = fixture.CreateContext();
        Assert.True(await db.AuditLogs.AnyAsync(l => l.Action == AuditActions.RoleSwitched && l.Details == Roles.DepartmentAdmin));
    }

    [Theory]
    [InlineData(Roles.DepartmentAdmin)]
    [InlineData(Roles.SystemAdmin)]
    [InlineData("Uydurma")]
    public async Task Advisor_cannot_switch_to_a_role_they_do_not_have(string role)
    {
        var login = await AcceptedLoginAsync(TestUsers.AdvisorEmail);

        var response = await SwitchRoleAsync(login, role);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task When_obis_changes_the_head_the_role_is_dropped_on_next_refresh()
    {
        var login = await AcceptedLoginAsync(TestUsers.HeadEmail);
        var admin = (await (await SwitchRoleAsync(login, Roles.DepartmentAdmin)).Content.ReadFromJsonAsync<AuthResponse>(TestUsers.Json))!;
        await using (var db = fixture.CreateContext())
        {
            await db.Departments.ExecuteUpdateAsync(u => u.SetProperty(d => d.HeadAdvisorId, (int?)null));
        }

        var refreshed = (await (await RefreshAsync(admin.RefreshToken!)).Content.ReadFromJsonAsync<AuthResponse>(TestUsers.Json))!;

        Assert.Equal([Roles.Advisor], refreshed.User.Roles);
        Assert.Equal([Roles.Advisor], refreshed.User.AvailableRoles);
    }

    [Fact]
    public async Task Protected_endpoint_without_token_returns_401()
    {
        var response = await fixture.Factory.CreateClient().GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Me_returns_current_user()
    {
        var auth = await LoginAsync(TestUsers.AdvisorEmail);

        var me = await AuthorizedClient(auth.AccessToken).GetFromJsonAsync<UserInfo>("/api/auth/me");

        Assert.Equal(TestUsers.AdvisorEmail, me!.UserName);
    }

    [Fact]
    public async Task Refresh_rotates_token_and_reusing_old_token_closes_all_sessions()
    {
        var first = await LoginAsync(TestUsers.AdvisorEmail);

        var refreshed = await RefreshAsync(first.RefreshToken!);
        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
        var second = (await refreshed.Content.ReadFromJsonAsync<AuthResponse>(TestUsers.Json))!;

        // Eski token ikinci kez kullanılamaz; kullanılması çalınma şüphesi sayılır ve yeni token da iptal edilir
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(first.RefreshToken!)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(second.RefreshToken!)).StatusCode);
    }

    [Fact]
    public async Task Logout_revokes_refresh_token()
    {
        var auth = await LoginAsync(TestUsers.AdvisorEmail);

        var logout = await AuthorizedClient(auth.AccessToken).PostAsJsonAsync("/api/auth/logout", new RefreshRequest(auth.RefreshToken));

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(auth.RefreshToken!)).StatusCode);
    }

    [Fact]
    public async Task Kvkk_consent_is_required_before_doing_anything_else()
    {
        var auth = await LoginAsync(TestUsers.AdvisorEmail);
        Assert.True(auth.User.KvkkConsentRequired);

        var blocked = await AuthorizedClient(auth.AccessToken).GetAsync("/api/students");
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        Assert.Equal("kvkk_consent_required", await ReadProblemCodeAsync(blocked));

        var consent = await AuthorizedClient(auth.AccessToken).PostAsJsonAsync("/api/kvkk/consent", TestUsers.StaffConsent);
        var afterConsent = (await consent.Content.ReadFromJsonAsync<AuthResponse>(TestUsers.Json))!;
        Assert.False(afterConsent.User.KvkkConsentRequired);

        Assert.Equal(HttpStatusCode.OK, (await AuthorizedClient(afterConsent.AccessToken).GetAsync("/api/students")).StatusCode);
        await using var db = fixture.CreateContext();
        Assert.True(await db.AuditLogs.AnyAsync(l => l.Action == AuditActions.KvkkConsentGiven));
    }

    [Fact]
    public async Task User_waiting_for_kvkk_consent_can_read_the_notice()
    {
        var auth = await LoginAsync(TestUsers.AdvisorEmail);

        var response = await AuthorizedClient(auth.AccessToken).GetAsync("/api/kvkk/notice");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Kvkk_notice_is_readable_without_login()
    {
        var notice = await fixture.Factory.CreateClient().GetFromJsonAsync<KvkkNotice>("/api/kvkk/notice");

        Assert.Equal("4.0", notice!.Version);
        Assert.Contains("Aydınlatma Metni", notice.Content);
        Assert.Contains("Öğrenci bilgi formu", notice.Content);   // 5.4: bilgi formu
        Assert.DoesNotContain("devamsızlık", notice.Content);        // 9.3: kapsam dışı veriler metinden çıktı
    }

    private Task<HttpResponseMessage> PostLoginAsync(string email, string password) =>
        TestUsers.PostLoginAsync(fixture.Factory, email, password);

    private Task<AuthResponse> LoginAsync(string email) => TestUsers.LoginAsync(fixture.Factory, email);

    /// <summary>Giriş + KVKK onayı; onaydan sonra gelen token çifti döner.</summary>
    private async Task<AuthResponse> AcceptedLoginAsync(string email)
    {
        var login = await LoginAsync(email);
        var consent = await AuthorizedClient(login.AccessToken).PostAsJsonAsync("/api/kvkk/consent", TestUsers.StaffConsent);
        return (await consent.Content.ReadFromJsonAsync<AuthResponse>(TestUsers.Json))!;
    }

    private Task<HttpResponseMessage> SwitchRoleAsync(AuthResponse auth, string role) =>
        AuthorizedClient(auth.AccessToken).PostAsJsonAsync("/api/auth/switch-role", new SwitchRoleRequest(role, auth.RefreshToken));

    private Task<HttpResponseMessage> RefreshAsync(string refreshToken) =>
        fixture.Factory.CreateClient().PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(refreshToken));

    private HttpClient AuthorizedClient(string accessToken) => TestUsers.AuthorizedClient(fixture.Factory, accessToken);

    private Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> WithAuthenticator(IObisAuthenticator authenticator) =>
        fixture.Factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton(authenticator)));

    private static async Task<string?> ReadProblemCodeAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.TryGetProperty("code", out var code) ? code.GetString() : null;
    }

    /// <summary>result null ise servise ulaşılamamış gibi davranır.</summary>
    private sealed class CountingAuthenticator(bool? result) : IObisAuthenticator
    {
        public int Calls { get; private set; }

        public Task<bool> VerifyAsync(string email, string password, CancellationToken cancellationToken = default)
        {
            Calls++;
            return result is { } value
                ? Task.FromResult(value)
                : throw new ObisAuthenticationUnavailableException("test: servis kapalı");
        }
    }
}
