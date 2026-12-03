using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Data.SqlClient;
using OgrenciDanismanlik.Api.Controllers;
using OgrenciDanismanlik.Domain;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>
/// Kaynak seçimi açık API: iki kaynak da test veritabanını kullanır (bağlantı başka veritabanına gitmez); servis adresleri
/// ulaşılamayan bir porttur, böylece senkronizasyon hızlıca "ulaşılamadı" ile biter ve dışarıya istek gitmez.
/// </summary>
public sealed class SourceSwitchApiFactory(string connectionString) : ApiFactory(connectionString)
{
    // Alan başlatıcısı: parametre sınıfta ayrıca saklanmaz (temel sınıf zaten saklıyor)
    private readonly string database = new SqlConnectionStringBuilder(connectionString).InitialCatalog;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Obis:Source", "Http");
        builder.UseSetting("Obis:Http:BaseUrl", "http://127.0.0.1:9/testapi");
        builder.UseSetting("Obis:Http:TimeoutSeconds", "2");
        builder.UseSetting("Obis:DepartmentCodes:0", "331100");
        builder.UseSetting("Obis:SourceSwitch:Enabled", "true");
        builder.UseSetting("Obis:SourceSwitch:Default", "Mock");
        foreach (var key in new[] { "Mock", "School" })
        {
            builder.UseSetting($"Obis:SourceSwitch:Options:{key}:Label", key);
            builder.UseSetting($"Obis:SourceSwitch:Options:{key}:BaseUrl", $"http://127.0.0.1:9/{key.ToLowerInvariant()}");
            builder.UseSetting($"Obis:SourceSwitch:Options:{key}:Database", database);
        }
    }
}

[Collection(DatabaseCollection.Name)]
public class DevObisSourceApiTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    private SourceSwitchApiFactory? switchable;

    public async Task InitializeAsync() => await fixture.ResetAsync();

    public async Task DisposeAsync()
    {
        if (switchable is not null)
        {
            await switchable.DisposeAsync();
        }
    }

    private SourceSwitchApiFactory Switchable => switchable ??= new SourceSwitchApiFactory(fixture.ConnectionString);

    [Fact]
    public async Task Endpoint_does_not_exist_when_switch_is_disabled()
    {
        var client = fixture.Factory.CreateClient();

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/dev/obis-source")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync("/api/dev/obis-source", new SelectObisSourceRequest("School"))).StatusCode);
    }

    [Fact]
    public async Task Lists_sources_and_rejects_unknown_source()
    {
        var client = Switchable.CreateClient();

        var info = await client.GetFromJsonAsync<ObisSourceResponse>("/api/dev/obis-source");
        Assert.Equal("Mock", info!.Current);
        Assert.Equal(["Mock", "School"], info.Options.Select(o => o.Key));
        Assert.False(info.Ready);                                   // veritabanı boş

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync("/api/dev/obis-source", new SelectObisSourceRequest("Yok"))).StatusCode);
    }

    [Fact]
    public async Task Switching_reports_unreachable_service_without_failing()
    {
        var response = await Switchable.CreateClient().PutAsJsonAsync("/api/dev/obis-source", new SelectObisSourceRequest("School"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var info = await response.Content.ReadFromJsonAsync<ObisSourceResponse>();
        Assert.Equal("School", info!.Current);
        Assert.False(info.Ready);
        Assert.StartsWith("OBİS servis", info.Message);      // "ulaşılamadı" ya da "zamanında yanıt vermedi"
    }

    [Fact]
    public async Task Tokens_from_another_source_are_rejected()
    {
        await TestUsers.CreateAsync(Switchable, "ayse.kaya", Roles.Advisor);
        var user = await TestUsers.ClientForAsync(Switchable, "ayse.kaya");                 // token "Mock" kaynağında üretildi
        var anonymous = Switchable.CreateClient();

        Assert.Equal(HttpStatusCode.NoContent, (await user.GetAsync("/api/terms/current")).StatusCode);

        await anonymous.PutAsJsonAsync("/api/dev/obis-source", new SelectObisSourceRequest("School"));
        Assert.Equal(HttpStatusCode.Unauthorized, (await user.GetAsync("/api/terms/current")).StatusCode);

        await anonymous.PutAsJsonAsync("/api/dev/obis-source", new SelectObisSourceRequest("Mock"));
        Assert.Equal(HttpStatusCode.NoContent, (await user.GetAsync("/api/terms/current")).StatusCode);
    }
}
