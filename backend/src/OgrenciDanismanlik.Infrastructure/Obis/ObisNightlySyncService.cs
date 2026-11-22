using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Notifications;
using OgrenciDanismanlik.Application.Obis;
using OgrenciDanismanlik.Domain.Enums;
using OgrenciDanismanlik.Infrastructure.Persistence;

namespace OgrenciDanismanlik.Infrastructure.Obis;

/// <summary>
/// Gece görevi (rapor 8.6 adım 1): her gün "Obis:NightlySync:Time"da (uygulamanın saat dilimi) senkronizasyonu çalıştırır,
/// ardından okunmuş eski bildirimleri temizler. "Obis:NightlySync:Enabled" false ise hiç başlamaz.
/// </summary>
public sealed class ObisNightlySyncService(
    ObisSyncRunner runner,
    IServiceScopeFactory scopes,
    IAppClock clock,
    TimeProvider time,
    IOptions<ObisOptions> options,
    IOptions<NotificationOptions> notificationOptions,
    ILogger<ObisNightlySyncService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var schedule = options.Value.NightlySync;
        if (!schedule.Enabled)
        {
            logger.LogInformation("Gece senkronizasyon görevi kapalı (Obis:NightlySync:Enabled = false).");
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            var next = SyncSchedule.NextRunUtc(clock.UtcNow, schedule.Time, clock.TimeZone);
            runner.NextScheduledRunUtc = next;
            logger.LogInformation("Sonraki OBİS senkronizasyonu: {Next:u} (UTC).", next);

            var delay = next - clock.UtcNow;
            if (delay > TimeSpan.Zero)
            {
                await Task.Delay(delay, time, stoppingToken);
            }

            await runner.RunAsync(SyncTrigger.Scheduled, stoppingToken);
            await DeleteExpiredNotificationsAsync(stoppingToken);
        }
    }

    /// <summary>Okunmuş ve saklama süresini (varsayılan 90 gün) aşmış bildirimleri siler; okunmamışlara dokunmaz.</summary>
    private async Task DeleteExpiredNotificationsAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var deleted = await NotificationRetention.DeleteExpiredAsync(
                db, clock.UtcNow, notificationOptions.Value.RetentionDays, cancellationToken);
            logger.LogInformation("{Count} eski okunmuş bildirim silindi.", deleted);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Eski bildirimler silinemedi; bir sonraki gece yeniden denenecek.");
        }
    }
}

/// <summary>appsettings.json içindeki "Notifications" bölümü.</summary>
public class NotificationOptions
{
    public const string SectionName = "Notifications";

    /// <summary>Okunmuş bildirimlerin saklanma süresi (gün).</summary>
    public int RetentionDays { get; set; } = NotificationRules.DefaultRetentionDays;
}

/// <summary>Okunmuş eski bildirimlerin silinmesi (gece görevinde çağrılır).</summary>
public static class NotificationRetention
{
    public static Task<int> DeleteExpiredAsync(AppDbContext db, DateTime utcNow, int retentionDays, CancellationToken cancellationToken)
    {
        var cutoff = NotificationRules.RetentionCutoff(utcNow, retentionDays);
        return db.Notifications.Where(n => n.ReadAt != null && n.ReadAt < cutoff).ExecuteDeleteAsync(cancellationToken);
    }
}
