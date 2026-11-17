using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OgrenciDanismanlik.Application.Obis;
using OgrenciDanismanlik.Infrastructure.Persistence;

namespace OgrenciDanismanlik.Infrastructure.Obis;

public static class ObisStartupSync
{
    /// <summary>
    /// "Obis:SyncOnStartup" açıksa ve öğrenci tablosu boşsa senkronizasyonu bir kez çalıştırır.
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
            return;
        }

        logger.LogInformation("Öğrenci tablosu boş; OBİS ({Source}) senkronizasyonu başlatılıyor.", options.Source);
        await scope.ServiceProvider.GetRequiredService<IObisSyncService>().RunAsync();
    }
}
