using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OgrenciDanismanlik.Infrastructure.Persistence;

namespace OgrenciDanismanlik.IntegrationTests;

[Collection(DatabaseCollection.Name)]
public class HealthCheckTests(TestDatabaseFixture fixture)
{
    [Fact]
    public async Task Health_endpoint_returns_ok_without_login()
    {
        var client = fixture.Factory.CreateClient();

        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public void Test_api_uses_test_database_not_development_database()
    {
        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.Equal(TestDatabaseFixture.TestDatabaseName, db.Database.GetDbConnection().Database);
    }
}
