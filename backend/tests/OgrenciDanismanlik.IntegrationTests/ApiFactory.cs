using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using OgrenciDanismanlik.Application.Emails;
using OgrenciDanismanlik.Infrastructure.Email;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>API'yi test veritabanına bağlı, açılış senkronizasyonu ve demo hesaplar kapalı olarak ayağa kaldırır.</summary>
public class ApiFactory(string connectionString) : WebApplicationFactory<Program>
{
    /// <summary>Testlerde yüklenen belgeler geçici bir klasöre yazılır; fabrika kapanınca silinir.</summary>
    public string DocumentStoragePath { get; } = Path.Combine(Path.GetTempPath(), "od-test-uploads-" + Guid.NewGuid().ToString("N"));

    /// <summary>Testlerde SMTP yerine bellek içi gönderici; mail kuyruğunu testler dağıtıcıyı doğrudan çağırarak işletir.</summary>
    public FakeEmailSender Emails { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Documents:StoragePath", DocumentStoragePath);
        builder.UseSetting("ConnectionStrings:Default", connectionString);
        // Geliştirme ayarındaki veritabanı adı testlerde geçersiz: aksi halde testler geliştirme veritabanına yönelir
        builder.UseSetting("Database:Name", "");
        builder.UseSetting("Database:MigrateOnStartup", "false");
        // Testler okulun servisine istek göndermez: sahte veri uygulamanın içinde üretilir
        builder.UseSetting("Obis:Source", "Fake");
        builder.UseSetting("Obis:Fake:Password", TestUsers.Password);       // sahte OBİS kimlik doğrulaması
        builder.UseSetting("Obis:DepartmentCodes:0", "331100");
        builder.UseSetting("Auth:SystemAdminEmails:0", TestUsers.SystemAdminEmail);
        builder.UseSetting("Obis:SyncOnStartup", "false");
        builder.UseSetting("Obis:NightlySync:Enabled", "false");
        builder.UseSetting("DemoUsers:Enabled", "false");
        builder.UseSetting("Jwt:SigningKey", "test-imzalama-anahtari-en-az-32-karakter-uzunlugunda");
        builder.UseSetting("WebAuth:AllowedOrigins:0", "http://localhost:5173");
        builder.UseSetting("Email:Enabled", "true");
        builder.UseSetting("Email:FromAddress", "danismanlik@test.local");
        // Geliştiricinin user-secrets'taki sunum yönlendirmesi (Email:TestRedirectTo) testlere sızmasın; yönlendirmeyi
        // sınayan testler kendi ayarını verir
        builder.UseSetting("Email:TestRedirectTo", "");
        // OBİS bağlantı paneli: izinli sunucular testte sabit (geliştirme ayarından bağımsız)
        builder.UseSetting("Obis:AllowedHosts:0", "obis.test");
        builder.UseSetting("Obis:AllowedHosts:1", "localhost");
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(Emails);
            // Arka plan görevi testlerde çalışmaz (zamanlamaya bağlı sonuç olmasın)
            var job = services.Single(d => d.ServiceType == typeof(IHostedService) && d.ImplementationType == typeof(EmailBackgroundService));
            services.Remove(job);
        });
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
