using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using OgrenciDanismanlik.Application.Auth;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;
using OgrenciDanismanlik.Infrastructure.Identity;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>
/// Testlerde kullanıcı oluşturma ve giriş yapmış HttpClient elde etme.
/// Yetki testleri token'ı doğrudan üretir (verilen rolle); gerçek giriş akışı (OBİS doğrulaması, rol hesaplama)
/// AuthTests ve WebCookieAuthTests'te, <see cref="SeedPeopleAsync"/> ile oluşturulan OBİS kayıtlarıyla sınanır.
/// </summary>
public static class TestUsers
{
    /// <summary>Testlerde uygulama içi sahte OBİS doğrulamasının kabul ettiği tek şifre (ApiFactory: Obis:Fake:Password).</summary>
    public const string Password = "Test1234";

    public const string AdvisorEmail = "ayse.kaya@selcuk.edu.tr";
    public const string HeadEmail = "bolum.baskani@selcuk.edu.tr";
    public const string StudentEmail = "220201034@ogr.selcuk.edu.tr";
    public const string SystemAdminEmail = "sistem.yonetici@selcuk.edu.tr";

    /// <summary>API ile aynı JSON ayarları (enum'lar metin).</summary>
    /// <summary>KVKK onay istekleri (9.3): rolün tüm maddeleri.</summary>
    public static readonly KvkkConsentRequest StudentConsent = new(KvkkConsentRules.StudentItems.Select(i => i.Key).ToList());
    public static readonly KvkkConsentRequest StaffConsent = new(KvkkConsentRules.StaffItems.Select(i => i.Key).ToList());

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    /// <summary>Giriş testleri için OBİS'ten gelmiş gibi kayıtlar: bölüm (başkanı H1), danışman A1, başkan H1, öğrenci.</summary>
    public sealed record People(int DepartmentId, int AdvisorId, int HeadId, int StudentId);

    public static async Task<People> SeedPeopleAsync(TestDatabaseFixture fixture)
    {
        await using var db = fixture.CreateContext();
        var department = new Department { Code = "331100", Name = "Bilgisayar Mühendisliği", FacultyName = "Teknoloji Fakültesi" };
        var advisor = new Advisor
        {
            StaffCode = "A1", Title = "Dr. Öğr. Üyesi", FirstName = "Ayşe", LastName = "Kaya", Department = department,
            Email = AdvisorEmail, LastSyncedAt = DateTime.UtcNow
        };
        var head = new Advisor
        {
            StaffCode = "H1", Title = "Prof. Dr.", FirstName = "Bölüm", LastName = "Başkanı", Department = department,
            Email = HeadEmail, LastSyncedAt = DateTime.UtcNow
        };
        var student = new Student
        {
            StudentNumber = "220201034", FirstName = "Mehmet", LastName = "Yılmaz", Department = department, ClassYear = 4,
            Status = StudentStatus.Active, Email = StudentEmail, EnrolledOn = new DateOnly(2022, 9, 1), LastSyncedAt = DateTime.UtcNow
        };
        db.AddRange(department, advisor, head, student);
        await db.SaveChangesAsync();
        department.HeadAdvisorId = head.Id;
        await db.SaveChangesAsync();
        return new People(department.Id, advisor.Id, head.Id, student.Id);
    }

    /// <summary>Hesabı doğrudan açar (şifresiz; giriş OBİS'te doğrulanır). Yetki testleri bu hesapla <see cref="ClientForAsync"/> kullanır.</summary>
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
        var result = await userManager.CreateAsync(user);
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Description)));
        await userManager.AddToRoleAsync(user, role);
        return user;
    }

    public static Task<HttpResponseMessage> PostLoginAsync(ApiFactory factory, string email, string password = Password) =>
        factory.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password));

    public static async Task<AuthResponse> LoginAsync(ApiFactory factory, string email, string password = Password)
    {
        var response = await PostLoginAsync(factory, email, password);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AuthResponse>(Json))!;
    }

    public static HttpClient AuthorizedClient(ApiFactory factory, string accessToken)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client;
    }

    /// <summary>
    /// <see cref="CreateAsync"/> ile açılan hesap için, hesaptaki rol ve kimliklerle doğrudan access token üretir ve token'lı istemci döner.
    /// (Giriş akışı OBİS kaydı ve e-posta gerektirir; yetki testlerinin konusu o değildir.)
    /// </summary>
    public static async Task<HttpClient> ClientForAsync(ApiFactory factory, string userName)
    {
        using var scope = factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var kvkkVersion = scope.ServiceProvider.GetRequiredService<IKvkkNoticeProvider>().GetNotice().Version;
        var user = await userManager.FindByNameAsync(userName) ?? throw new InvalidOperationException($"Test kullanıcısı yok: {userName}");
        var roles = (await userManager.GetRolesAsync(user)).ToList();

        var info = new UserInfo(user.Id, user.UserName!, user.DisplayName, roles, roles,
            user.StudentId, user.AdvisorId, user.DepartmentId, user.KvkkConsentVersion != kvkkVersion);
        var (token, _) = scope.ServiceProvider.GetRequiredService<ITokenService>().CreateAccessToken(info);
        return AuthorizedClient(factory, token);
    }
}
