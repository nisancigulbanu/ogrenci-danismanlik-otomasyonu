using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using OgrenciDanismanlik.Application.Auth;
using OgrenciDanismanlik.Infrastructure.Identity;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>Testlerde kullanıcı oluşturma ve giriş yapmış HttpClient elde etme.</summary>
public static class TestUsers
{
    public const string Password = "Test1234";

    /// <summary>API ile aynı JSON ayarları (enum'lar metin).</summary>
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public static async Task<AppUser> CreateAsync(
        ApiFactory factory, string userName, string role, bool kvkkAccepted = true,
        int? studentId = null, int? advisorId = null, int? departmentId = null)
    {
        using var scope = factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var kvkkVersion = scope.ServiceProvider.GetRequiredService<IKvkkNoticeProvider>().GetNotice().Version;

        var user = new AppUser
        {
            UserName = userName, DisplayName = userName, StudentId = studentId, AdvisorId = advisorId, DepartmentId = departmentId,
            KvkkConsentVersion = kvkkAccepted ? kvkkVersion : null
        };
        var result = await userManager.CreateAsync(user, Password);
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Description)));
        await userManager.AddToRoleAsync(user, role);
        return user;
    }

    public static Task<HttpResponseMessage> PostLoginAsync(ApiFactory factory, string userName, string password = Password) =>
        factory.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest(userName, password));

    public static async Task<AuthResponse> LoginAsync(ApiFactory factory, string userName, string password = Password)
    {
        var response = await PostLoginAsync(factory, userName, password);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
    }

    public static HttpClient AuthorizedClient(ApiFactory factory, string accessToken)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client;
    }

    /// <summary>Kullanıcı adıyla giriş yapar ve token'lı istemci döner.</summary>
    public static async Task<HttpClient> ClientForAsync(ApiFactory factory, string userName) =>
        AuthorizedClient(factory, (await LoginAsync(factory, userName)).AccessToken);
}
