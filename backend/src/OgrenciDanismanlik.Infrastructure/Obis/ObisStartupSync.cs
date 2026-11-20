using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Alerts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OgrenciDanismanlik.Application.Obis;
using OgrenciDanismanlik.Infrastructure.Persistence;

namespace OgrenciDanismanlik.Infrastructure.Obis;

public static class ObisStartupSync
{
    /// <summary>
    /// "Obis:SyncOnStartup" açıksa ve öğrenci tablosu boşsa senkronizasyonu bir kez çalıştırır; doluysa yalnızca uyarıları değerlendirir.
    /// Geliştirme ortamında boş veritabanını sahte veriyle doldurmak içindir; gece çalışan görev 4.2'de eklenecek.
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
            // Veri zaten var: yalnızca uyarıları güncel eşik ve tarihle yeniden değerlendir (sync sonrası da çalışır)
            var result = await scope.ServiceProvider.GetRequiredService<IAlertEvaluator>().EvaluateAsync();
            logger.LogInformation("Uyarılar değerlendirildi: {Created} yeni, {Reopened} yeniden açıldı, {Resolved} kapandı.",
                result.Created, result.Reopened, result.Resolved);
            return;
        }

        logger.LogInformation("Öğrenci tablosu boş; OBİS ({Source}) senkronizasyonu başlatılıyor.", options.Source);
        await scope.ServiceProvider.GetRequiredService<IObisSyncService>().RunAsync();
    }
}
