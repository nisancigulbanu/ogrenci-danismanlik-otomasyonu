using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using OgrenciDanismanlik.Application.Auth;
using OgrenciDanismanlik.Domain;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>Web istemcisi: refresh token'ın httpOnly cookie'de taşınması ve CSRF korumaları.</summary>
[Collection(DatabaseCollection.Name)]
public class WebCookieAuthTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    private const string WebOrigin = "http://localhost:5173";

    public async Task InitializeAsync()
    {
        await fixture.ResetAsync();
        await TestUsers.SeedPeopleAsync(fixture);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Web_login_puts_refresh_token_only_in_httponly_cookie()
    {
        var response = await SendAsync(HttpMethod.Post, "/api/auth/login", new LoginRequest(TestUsers.AdvisorEmail, TestUsers.Password));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var auth = (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
        Assert.Null(auth.RefreshToken);                                       // gövdede yok
        Assert.False(string.IsNullOrEmpty(auth.AccessToken));

        var cookie = RefreshCookieHeader(response);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/api/auth", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("expires", cookie, StringComparison.OrdinalIgnoreCase);   // "Beni hatırla" yok: oturum cookie'si
    }

    [Fact]
    public async Task Remember_me_makes_cookie_persistent()
    {
        var response = await SendAsync(HttpMethod.Post, "/api/auth/login", new LoginRequest(TestUsers.AdvisorEmail, TestUsers.Password, RememberMe: true));

        Assert.Contains("expires", RefreshCookieHeader(response), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Web_refresh_uses_cookie_and_rotates_it()
    {
        var login = await SendAsync(HttpMethod.Post, "/api/auth/login", new LoginRequest(TestUsers.AdvisorEmail, TestUsers.Password));
        var cookies = CookiesFrom(login);

        var refresh = await SendAsync(HttpMethod.Post, "/api/auth/refresh", cookies: cookies);
        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
        var rotated = CookiesFrom(refresh);
        Assert.NotEqual(cookies, rotated);

        // Eski cookie ile ikinci kez yenileme yapılamaz
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(HttpMethod.Post, "/api/auth/refresh", cookies: cookies)).StatusCode);
    }

    [Theory]
    [InlineData("https://kotu-site.example")]
    [InlineData(null)]                                                       // Origin hiç yok
    public async Task Web_requests_from_foreign_or_missing_origin_are_rejected(string? origin)
    {
        var login = await SendAsync(HttpMethod.Post, "/api/auth/login", new LoginRequest(TestUsers.AdvisorEmail, TestUsers.Password), origin: origin);
        var refresh = await SendAsync(HttpMethod.Post, "/api/auth/refresh", origin: origin);

        Assert.Equal(HttpStatusCode.Forbidden, login.StatusCode);
        Assert.Equal("origin_rejected", await ReadCodeAsync(login));
        Assert.Equal(HttpStatusCode.Forbidden, refresh.StatusCode);
    }

    [Fact]
    public async Task Cookie_is_ignored_without_web_client_header()
    {
        var login = await SendAsync(HttpMethod.Post, "/api/auth/login", new LoginRequest(TestUsers.AdvisorEmail, TestUsers.Password));

        // Başka bir site cookie'yi gönderdirse bile özel başlığı ekleyemez; başlık yoksa cookie kullanılmaz
        var refresh = await SendAsync(HttpMethod.Post, "/api/auth/refresh", new RefreshRequest(null), cookies: CookiesFrom(login), webClient: false);

        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
    }

    [Fact]
    public async Task Web_logout_clears_cookie_and_ends_session()
    {
        var login = await SendAsync(HttpMethod.Post, "/api/auth/login", new LoginRequest(TestUsers.AdvisorEmail, TestUsers.Password));
        var cookies = CookiesFrom(login);
        var accessToken = (await login.Content.ReadFromJsonAsync<AuthResponse>())!.AccessToken;

        var logout = await SendAsync(HttpMethod.Post, "/api/auth/logout", cookies: cookies, bearer: accessToken);

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Contains("expires=thu, 01 jan 1970", RefreshCookieHeader(logout), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(HttpMethod.Post, "/api/auth/refresh", cookies: cookies)).StatusCode);
    }

    [Fact]
    public async Task Web_role_switch_uses_cookie_and_rotates_it()
    {
        var login = await SendAsync(HttpMethod.Post, "/api/auth/login", new LoginRequest(TestUsers.HeadEmail, TestUsers.Password));
        var cookies = CookiesFrom(login);
        var accessToken = (await login.Content.ReadFromJsonAsync<AuthResponse>(TestUsers.Json))!.AccessToken;
        var consent = await SendAsync(HttpMethod.Post, "/api/kvkk/consent", TestUsers.StaffConsent, cookies: cookies, bearer: accessToken);
        accessToken = (await consent.Content.ReadFromJsonAsync<AuthResponse>(TestUsers.Json))!.AccessToken;

        var switched = await SendAsync(HttpMethod.Post, "/api/auth/switch-role", new SwitchRoleRequest(Roles.DepartmentAdmin),
            cookies: cookies, bearer: accessToken);

        Assert.Equal(HttpStatusCode.OK, switched.StatusCode);
        var auth = (await switched.Content.ReadFromJsonAsync<AuthResponse>(TestUsers.Json))!;
        Assert.Null(auth.RefreshToken);                                       // gövdede yok, cookie'de
        Assert.Equal([Roles.DepartmentAdmin], auth.User.Roles);
        var rotated = CookiesFrom(switched);
        Assert.NotEqual(cookies, rotated);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(HttpMethod.Post, "/api/auth/refresh", cookies: cookies)).StatusCode);
    }

    private Task<HttpResponseMessage> SendAsync(
        HttpMethod method, string url, object? body = null, string? cookies = null,
        string? origin = WebOrigin, bool webClient = true, string? bearer = null)
    {
        var request = new HttpRequestMessage(method, url) { Content = body is null ? null : JsonContent.Create(body) };
        if (webClient)
        {
            request.Headers.Add("X-Auth-Client", "web");
        }
        if (origin is not null)
        {
            request.Headers.Add("Origin", origin);
        }
        if (cookies is not null)
        {
            request.Headers.Add("Cookie", cookies);
        }
        if (bearer is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        }
        return fixture.Factory.CreateClient().SendAsync(request);
    }

    private static string RefreshCookieHeader(HttpResponseMessage response) =>
        response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("od_refresh="));

    /// <summary>Yanıttaki Set-Cookie'lerden bir sonraki istekte gönderilecek "Cookie" başlığını üretir.</summary>
    private static string CookiesFrom(HttpResponseMessage response) =>
        string.Join("; ", response.Headers.GetValues("Set-Cookie").Select(c => c.Split(';')[0]));

    private static async Task<string?> ReadCodeAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.TryGetProperty("code", out var code) ? code.GetString() : null;
    }
}
