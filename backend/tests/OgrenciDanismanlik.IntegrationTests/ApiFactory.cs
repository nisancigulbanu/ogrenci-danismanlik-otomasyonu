using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>API'yi test veritabanına bağlı, açılış senkronizasyonu ve demo hesaplar kapalı olarak ayağa kaldırır.</summary>
public class ApiFactory(string connectionString) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Default", connectionString);
        builder.UseSetting("Obis:SyncOnStartup", "false");
        builder.UseSetting("DemoUsers:Enabled", "false");
        builder.UseSetting("Jwt:SigningKey", "test-imzalama-anahtari-en-az-32-karakter-uzunlugunda");
        builder.UseSetting("WebAuth:AllowedOrigins:0", "http://localhost:5173");
    }
}
