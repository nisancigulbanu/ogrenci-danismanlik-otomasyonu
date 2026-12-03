using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>API'yi test veritabanına bağlı, açılış senkronizasyonu ve demo hesaplar kapalı olarak ayağa kaldırır.</summary>
public class ApiFactory(string connectionString) : WebApplicationFactory<Program>
{
    /// <summary>Testlerde yüklenen belgeler geçici bir klasöre yazılır; fabrika kapanınca silinir.</summary>
    public string DocumentStoragePath { get; } = Path.Combine(Path.GetTempPath(), "od-test-uploads-" + Guid.NewGuid().ToString("N"));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Documents:StoragePath", DocumentStoragePath);
        builder.UseSetting("ConnectionStrings:Default", connectionString);
        // Testler sahte OBİS servisinin çalışmasına bağlı olmasın: aynı sahte veri uygulamanın içinde üretilir
        builder.UseSetting("Obis:Source", "Fake");
        builder.UseSetting("Obis:Fake:Password", TestUsers.Password);       // sahte OBİS kimlik doğrulaması
        // Geliştirme ayarındaki kaynak seçimi testlerde kapalı: aksi halde bağlantı başka veritabanına yönelebilir
        builder.UseSetting("Obis:SourceSwitch:Enabled", "false");
        builder.UseSetting("Auth:SystemAdminEmails:0", TestUsers.SystemAdminEmail);
        builder.UseSetting("Obis:SyncOnStartup", "false");
        builder.UseSetting("Obis:NightlySync:Enabled", "false");
        builder.UseSetting("DemoUsers:Enabled", "false");
        builder.UseSetting("Jwt:SigningKey", "test-imzalama-anahtari-en-az-32-karakter-uzunlugunda");
        builder.UseSetting("WebAuth:AllowedOrigins:0", "http://localhost:5173");
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        if (Directory.Exists(DocumentStoragePath))
        {
            Directory.Delete(DocumentStoragePath, recursive: true);
        }
        GC.SuppressFinalize(this);
    }
}
