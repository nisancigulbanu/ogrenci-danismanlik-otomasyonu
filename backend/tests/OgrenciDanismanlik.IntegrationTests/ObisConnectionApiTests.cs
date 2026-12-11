using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OgrenciDanismanlik.Application.Obis;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Infrastructure.Obis;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>
/// OBİS bağlantı ayarları paneli (9.2): bölüm başkanı ve sistem yöneticisi değiştirir, diğer roller göremez; adres yalnızca
/// izinli sunuculara; API anahtarı şifreli saklanır ve hiçbir yanıtta ya da işlem kaydında görünmez. Testler dışarıya
/// istek atmaz (izinli sunucular "obis.test" ve "localhost"; sınamada kapalı bir yerel port kullanılır).
/// </summary>
[Collection(DatabaseCollection.Name)]
public class ObisConnectionApiTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    private const string Url = "api/settings/obis-connection";
    private const string Secret = "cok-gizli-anahtar-123";

    private TestUsers.People _people = null!;

    public async Task InitializeAsync()
    {
        await fixture.ResetAsync();
        _people = await TestUsers.SeedPeopleAsync(fixture);
        await TestUsers.CreateAsync(fixture.Factory, "baskan", Roles.DepartmentAdmin, advisorId: _people.HeadId, departmentId: _people.DepartmentId);
        await TestUsers.CreateAsync(fixture.Factory, "yonetici", Roles.SystemAdmin);
        await TestUsers.CreateAsync(fixture.Factory, "danisman", Roles.Advisor, advisorId: _people.AdvisorId);
        await TestUsers.CreateAsync(fixture.Factory, "ogrenci", Roles.Student, studentId: _people.StudentId);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory]
    [InlineData("danisman")]
    [InlineData("ogrenci")]
    public async Task Advisor_and_student_cannot_see_or_change_the_connection(string user)
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, user);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(Url)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync(Url, Valid())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync($"{Url}/test", new ObisConnectionTestRequest("https://obis.test/api", null, 5))).StatusCode);
    }

    [Fact]
    public async Task Anonymous_request_is_rejected() =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await fixture.Factory.CreateClient().GetAsync(Url)).StatusCode);

    [Theory]
    [InlineData("baskan")]
    [InlineData("yonetici")]
    public async Task Head_and_system_admin_see_file_defaults_until_saved(string user)
    {
        var dto = await (await TestUsers.ClientForAsync(fixture.Factory, user)).GetFromJsonAsync<ObisConnectionDto>(Url, TestUsers.Json);

        Assert.Equal("File", dto!.Origin);
        Assert.Null(dto.UpdatedAt);
        Assert.Equal(["obis.test", "localhost"], dto.AllowedHosts.Take(2));
        Assert.Equal("Fake", dto.DataSource);
    }

    [Fact]
    public async Task Head_saves_the_connection_and_the_key_is_never_returned_or_logged()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "baskan");

        var response = await client.PutAsJsonAsync(Url, Valid() with { ApiKey = Secret });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var raw = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain(Secret, raw);

        var dto = await client.GetFromJsonAsync<ObisConnectionDto>(Url, TestUsers.Json);
        Assert.Equal(("Panel", "https://obis.test/api", true), (dto!.Origin, dto.BaseUrl, dto.HasApiKey));
        Assert.Equal(["033001", "033002"], dto.DepartmentCodes);
        Assert.Equal("Prof. Dr. Bölüm Başkanı", dto.UpdatedByName);

        await using var db = fixture.CreateContext();
        var saved = await db.ObisConnectionSettings.SingleAsync();
        Assert.NotNull(saved.ApiKeyProtected);
        Assert.DoesNotContain(Secret, saved.ApiKeyProtected);                  // şifreli
        var logs = await db.AuditLogs.Where(l => l.EntityType == nameof(Domain.Entities.ObisConnectionSettings)).ToListAsync();
        Assert.NotEmpty(logs);
        Assert.All(logs, l => Assert.DoesNotContain(Secret, l.Details ?? ""));  // işlem kaydında anahtar yok
        Assert.Contains(logs, l => (l.Details ?? "").Contains("https://obis.test/api"));
    }

    [Fact]
    public async Task Empty_key_keeps_the_saved_key_and_remove_clears_it()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "yonetici");
        await client.PutAsJsonAsync(Url, Valid() with { ApiKey = Secret });

        await client.PutAsJsonAsync(Url, Valid() with { ApiKey = null, RequestDelayMilliseconds = 500 });
        var kept = await client.GetFromJsonAsync<ObisConnectionDto>(Url, TestUsers.Json);
        Assert.Equal((true, 500, "Sistem yöneticisi"), (kept!.HasApiKey, kept.RequestDelayMilliseconds, kept.UpdatedByName));
        Assert.Equal(Secret, (await Provider()).ApiKey);

        await client.PutAsJsonAsync(Url, Valid() with { RemoveApiKey = true });
        Assert.False((await client.GetFromJsonAsync<ObisConnectionDto>(Url, TestUsers.Json))!.HasApiKey);
        Assert.Null((await Provider()).ApiKey);
    }

    [Theory]
    [InlineData("https://kotu.example.com/api")]
    [InlineData("http://obis.test/api")]
    public async Task Address_outside_allowed_hosts_or_without_https_is_rejected(string url)
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "baskan");

        var response = await client.PutAsJsonAsync(Url, Valid() with { BaseUrl = url });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonObject>();
        Assert.NotNull(body!["errors"]!["baseUrl"]);

        // Sınama da izinli olmayan adrese istek atmaz
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync($"{Url}/test", new ObisConnectionTestRequest(url, null, 5))).StatusCode);
        await using var db = fixture.CreateContext();
        Assert.False(await db.ObisConnectionSettings.AnyAsync());
    }

    [Fact]
    public async Task Saved_settings_become_the_connection_used_for_sync_and_login()
    {
        Assert.Equal("File", (await (await TestUsers.ClientForAsync(fixture.Factory, "baskan")).GetFromJsonAsync<ObisConnectionDto>(Url, TestUsers.Json))!.Origin);

        await (await TestUsers.ClientForAsync(fixture.Factory, "baskan")).PutAsJsonAsync(Url, Valid() with { TimeoutSeconds = 45 });

        var connection = await Provider();
        Assert.Equal(new Uri("https://obis.test/api/"), connection.BaseUri);
        Assert.Equal(["033001", "033002"], connection.DepartmentCodes);
        Assert.Equal((300, 45), (connection.RequestDelayMilliseconds, connection.TimeoutSeconds));
    }

    [Fact]
    public async Task Connection_test_reports_unreachable_service_without_failing_the_request()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "baskan");

        // Kapalı yerel port: dışarıya istek gitmez, servis "ulaşılamadı" der
        var response = await client.PostAsJsonAsync($"{Url}/test", new ObisConnectionTestRequest("http://localhost:9/testapi", null, 5));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<ObisConnectionTestResult>(TestUsers.Json);
        Assert.False(result!.Succeeded);
        Assert.Contains("ulaşılamadı", result.Message);
    }

    private static ObisConnectionRequest Valid() => new("https://obis.test/api/", null, false, ["33001", "033002"], 300, 30);

    private async Task<ObisConnection> Provider()
    {
        using var scope = fixture.Factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IObisConnectionProvider>().GetAsync();
    }
}
