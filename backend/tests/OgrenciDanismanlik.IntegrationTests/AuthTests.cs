using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.Auth;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;
using OgrenciDanismanlik.Infrastructure.Identity;

namespace OgrenciDanismanlik.IntegrationTests;

[Collection(DatabaseCollection.Name)]
public class AuthTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    private const string Password = TestUsers.Password;

    public Task InitializeAsync() => fixture.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Login_with_valid_credentials_returns_tokens_and_is_audited()
    {
        var user = await CreateUserAsync("ayse.kaya", Roles.Advisor);

        var auth = await LoginAsync("ayse.kaya", Password);

        Assert.False(string.IsNullOrEmpty(auth.AccessToken));
        Assert.False(string.IsNullOrEmpty(auth.RefreshToken));
        Assert.Equal([Roles.Advisor], auth.User.Roles);
        await using var db = fixture.CreateContext();
        Assert.True(await db.AuditLogs.AnyAsync(l => l.Action == AuditActions.LoginSucceeded && l.UserId == user.Id));
    }

    [Fact]
    public async Task Login_with_wrong_password_returns_401_with_turkish_message()
    {
        await CreateUserAsync("ayse.kaya", Roles.Advisor);

        var response = await PostLoginAsync("ayse.kaya", "Yanlis999");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains("Kullanıcı adı veya şifre hatalı.", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Account_is_locked_after_five_failed_attempts()
    {
        await CreateUserAsync("ayse.kaya", Roles.Advisor);
        for (var i = 0; i < AuthService.MaxFailedAttempts; i++)
        {
            await PostLoginAsync("ayse.kaya", "Yanlis999");
        }

        // Doğru şifreyle bile kilitli
        var response = await PostLoginAsync("ayse.kaya", Password);

        Assert.Equal(HttpStatusCode.Locked, response.StatusCode);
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
        await CreateUserAsync("ayse.kaya", Roles.Advisor);
        var auth = await LoginAsync("ayse.kaya", Password);

        var me = await AuthorizedClient(auth.AccessToken).GetFromJsonAsync<UserInfo>("/api/auth/me");

        Assert.Equal("ayse.kaya", me!.UserName);
    }

    [Fact]
    public async Task Refresh_rotates_token_and_reusing_old_token_closes_all_sessions()
    {
        await CreateUserAsync("ayse.kaya", Roles.Advisor);
        var first = await LoginAsync("ayse.kaya", Password);
        var client = fixture.Factory.CreateClient();

        var refreshed = await client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(first.RefreshToken));
        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
        var second = (await refreshed.Content.ReadFromJsonAsync<AuthResponse>())!;

        // Eski token ikinci kez kullanılamaz; kullanılması çalınma şüphesi sayılır ve yeni token da iptal edilir
        var reuse = await client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(first.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, reuse.StatusCode);
        var afterReuse = await client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(second.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, afterReuse.StatusCode);
    }

    [Fact]
    public async Task Logout_revokes_refresh_token()
    {
        await CreateUserAsync("ayse.kaya", Roles.Advisor);
        var auth = await LoginAsync("ayse.kaya", Password);

        var logout = await AuthorizedClient(auth.AccessToken).PostAsJsonAsync("/api/auth/logout", new RefreshRequest(auth.RefreshToken));
        var refresh = await fixture.Factory.CreateClient().PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(auth.RefreshToken));

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
    }

    [Fact]
    public async Task Student_cannot_reset_passwords()
    {
        await CreateUserAsync("220201034", Roles.Student);
        await CreateUserAsync("ayse.kaya", Roles.Advisor);
        var auth = await LoginAsync("220201034", Password);

        var response = await AuthorizedClient(auth.AccessToken).PostAsync("/api/admin/users/ayse.kaya/reset-password", null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Department_admin_cannot_reset_system_admin_password()
    {
        await CreateUserAsync("bolum.admin", Roles.DepartmentAdmin);
        await CreateUserAsync("sistem.admin", Roles.SystemAdmin);
        var auth = await LoginAsync("bolum.admin", Password);

        var response = await AuthorizedClient(auth.AccessToken).PostAsync("/api/admin/users/sistem.admin/reset-password", null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Reset_user_must_change_password_before_doing_anything_else()
    {
        await CreateUserAsync("sistem.admin", Roles.SystemAdmin);
        await CreateUserAsync("bolum.admin", Roles.DepartmentAdmin);
        await CreateUserAsync("220201034", Roles.Student);
        var systemAdmin = await LoginAsync("sistem.admin", Password);

        var reset = await AuthorizedClient(systemAdmin.AccessToken).PostAsync("/api/admin/users/bolum.admin/reset-password", null);
        Assert.Equal(HttpStatusCode.OK, reset.StatusCode);
        var temporaryPassword = (await reset.Content.ReadFromJsonAsync<PasswordResetResponse>())!.TemporaryPassword;

        // Eski şifre artık çalışmaz, geçici şifreyle girilir ama şifre değişene kadar diğer işlemler engellenir
        Assert.Equal(HttpStatusCode.Unauthorized, (await PostLoginAsync("bolum.admin", Password)).StatusCode);
        var admin = await LoginAsync("bolum.admin", temporaryPassword);
        Assert.True(admin.User.MustChangePassword);
        var blocked = await AuthorizedClient(admin.AccessToken).PostAsync("/api/admin/users/220201034/reset-password", null);
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        Assert.Equal("password_change_required", await ReadProblemCodeAsync(blocked));

        var changed = await AuthorizedClient(admin.AccessToken).PostAsJsonAsync("/api/auth/change-password",
            new ChangePasswordRequest(temporaryPassword, "YeniSifre123"));
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        var afterChange = (await changed.Content.ReadFromJsonAsync<AuthResponse>())!;

        var allowed = await AuthorizedClient(afterChange.AccessToken).PostAsync("/api/admin/users/220201034/reset-password", null);
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
    }

    [Fact]
    public async Task Change_password_with_wrong_current_password_returns_turkish_error()
    {
        await CreateUserAsync("ayse.kaya", Roles.Advisor);
        var auth = await LoginAsync("ayse.kaya", Password);

        var response = await AuthorizedClient(auth.AccessToken).PostAsJsonAsync("/api/auth/change-password",
            new ChangePasswordRequest("Yanlis999", "YeniSifre123"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Mevcut şifre hatalı.", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Kvkk_consent_is_required_before_doing_anything_else()
    {
        await CreateUserAsync("bolum.admin", Roles.DepartmentAdmin, kvkkAccepted: false);
        await CreateUserAsync("220201034", Roles.Student);
        var auth = await LoginAsync("bolum.admin", Password);
        Assert.True(auth.User.KvkkConsentRequired);

        var blocked = await AuthorizedClient(auth.AccessToken).PostAsync("/api/admin/users/220201034/reset-password", null);
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        Assert.Equal("kvkk_consent_required", await ReadProblemCodeAsync(blocked));

        var consent = await AuthorizedClient(auth.AccessToken).PostAsync("/api/kvkk/consent", null);
        var afterConsent = (await consent.Content.ReadFromJsonAsync<AuthResponse>())!;
        Assert.False(afterConsent.User.KvkkConsentRequired);

        var allowed = await AuthorizedClient(afterConsent.AccessToken).PostAsync("/api/admin/users/220201034/reset-password", null);
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        await using var db = fixture.CreateContext();
        Assert.True(await db.AuditLogs.AnyAsync(l => l.Action == AuditActions.KvkkConsentGiven));
    }

    [Fact]
    public async Task User_waiting_for_kvkk_consent_can_read_the_notice()
    {
        await CreateUserAsync("bolum.admin", Roles.DepartmentAdmin, kvkkAccepted: false);
        var auth = await LoginAsync("bolum.admin", Password);

        var response = await AuthorizedClient(auth.AccessToken).GetAsync("/api/kvkk/notice");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Kvkk_notice_is_readable_without_login()
    {
        var notice = await fixture.Factory.CreateClient().GetFromJsonAsync<KvkkNotice>("/api/kvkk/notice");

        Assert.Equal("1.0", notice!.Version);
        Assert.Contains("Aydınlatma Metni", notice.Content);
    }

    [Fact]
    public async Task Student_deactivated_in_obis_cannot_log_in()
    {
        int studentId;
        await using (var db = fixture.CreateContext())
        {
            var student = new Student
            {
                StudentNumber = "210201099", FirstName = "Pasif", LastName = "Öğrenci", ClassYear = 4,
                Status = StudentStatus.Graduated, Email = "210201099@test.local", EnrolledOn = new DateOnly(2021, 9, 1),
                IsActive = false, LastSyncedAt = DateTime.UtcNow,
                Department = new Department { Code = "BM", Name = "Bilgisayar Mühendisliği", FacultyName = "Mühendislik" }
            };
            db.Students.Add(student);
            await db.SaveChangesAsync();
            studentId = student.Id;
        }
        await CreateUserAsync("210201099", Roles.Student, studentId: studentId);

        var response = await PostLoginAsync("210201099", Password);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private Task<AppUser> CreateUserAsync(string userName, string role, bool kvkkAccepted = true, int? studentId = null) =>
        TestUsers.CreateAsync(fixture.Factory, userName, role, kvkkAccepted, studentId);

    private Task<HttpResponseMessage> PostLoginAsync(string userName, string password) =>
        TestUsers.PostLoginAsync(fixture.Factory, userName, password);

    private Task<AuthResponse> LoginAsync(string userName, string password) =>
        TestUsers.LoginAsync(fixture.Factory, userName, password);

    private HttpClient AuthorizedClient(string accessToken) => TestUsers.AuthorizedClient(fixture.Factory, accessToken);

    private static async Task<string?> ReadProblemCodeAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.TryGetProperty("code", out var code) ? code.GetString() : null;
    }
}
