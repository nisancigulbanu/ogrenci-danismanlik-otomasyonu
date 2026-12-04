using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Alerts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OgrenciDanismanlik.Application.Obis;
using OgrenciDanismanlik.Domain.Enums;
using OgrenciDanismanlik.Infrastructure.Persistence;

namespace OgrenciDanismanlik.Infrastructure.Obis;

public static class ObisStartupSync
{
    /// <summary>
    /// Geliştirmede OBİS kaynağı seçimi açıksa (Obis:SourceSwitch) varsayılan kaynağın veritabanını hazırlar: migration'lar
    /// uygulanır, veritabanı boşsa senkronizasyon çalışır. Hata olursa (ör. servis kapalı) uygulama yine açılır; giriş
    /// ekranındaki kaynak seçicisinden tekrar denenebilir.
    /// </summary>
    public static async Task PrepareObisSourceOnStartupAsync(this IServiceProvider services)
    {
        var selector = services.GetRequiredService<IObisSourceSelector>();
        if (!selector.Enabled)
        {
            return;
        }
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(ObisStartupSync));
        try
        {
            var status = await services.GetRequiredService<ObisSourceSwitcher>().PrepareCurrentAsync();
            logger.LogInformation("OBİS kaynağı {Source}: {Students} aktif öğrenci{Message}.", status.Key, status.Students,
                status.Message is null ? "" : $" ({status.Message})");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "OBİS kaynağı {Source} hazırlanamadı.", selector.CurrentKey);
        }
    }

    /// <summary>
    /// "Obis:SyncOnStartup" açıksa ve öğrenci tablosu boşsa senkronizasyonu bir kez çalıştırır.
    /// Geliştirme ortamında boş veritabanını sahte veriyle doldurmak içindir; düzenli çalışma ObisNightlySyncService'tedir.
    /// </summary>
    public static async Task SyncObisOnStartupIfEmptyAsync(this IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var options = scope.ServiceProvider.GetRequiredService<IOptions<ObisOptions>>().Value;
        if (!options.SyncOnStartup)
        {
            return;
        }

        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(ObisStartupSync));
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        if ((await db.Database.GetPendingMigrationsAsync()).Any())
        {
            logger.LogWarning("Uygulanmamış migration var; OBİS senkronizasyonu atlandı. Önce 'dotnet ef database update' çalıştırın.");
            return;
        }
        if (await db.Students.AnyAsync())
        {
            return;
        }

        logger.LogInformation("Öğrenci tablosu boş; OBİS ({Source}) senkronizasyonu başlatılıyor.", options.Source);
        // İlk kurulum: tüm atamalar "yeni" görünür; bildirim üretilmez
        await scope.ServiceProvider.GetRequiredService<IObisSyncService>().RunAsync(SyncTrigger.Startup, notify: false);
    }

    /// <summary>
    /// "Obis:SyncOnStartup" açıksa uyarıları bir kez değerlendirir. Demo verisi (kullanıcılar, notlar, müfredat)
    /// yüklendikten SONRA çağrılır; böylece müfredata bağlı eksik ders uyarıları da ilk açılışta oluşur.
    /// </summary>
    public static async Task EvaluateAlertsOnStartupAsync(this IServiceProvider services)
    {
        using var scope = services.CreateScope();
        if (!scope.ServiceProvider.GetRequiredService<IOptions<ObisOptions>>().Value.SyncOnStartup)
        {
            return;
        }
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if ((await db.Database.GetPendingMigrationsAsync()).Any() || !await db.Students.AnyAsync())
        {
            return;
        }

        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(ObisStartupSync));
        var result = await scope.ServiceProvider.GetRequiredService<IAlertEvaluator>().EvaluateAsync(notify: false);
        logger.LogInformation("Uyarılar değerlendirildi: {Created} yeni, {Reopened} yeniden açıldı, {Resolved} kapandı.",
            result.Created, result.Reopened, result.Resolved);
    }
}
