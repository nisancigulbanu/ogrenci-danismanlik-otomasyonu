using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Emails;

namespace OgrenciDanismanlik.Infrastructure.Email;

/// <summary>
/// Mail arka plan görevi (8.7). "Email:Enabled" false ise hiç başlamaz.
/// - 10 saniyede bir kuyruktaki zamanı gelmiş mailleri gönderir (dakikada en çok Email:MaxPerMinute).
/// - Her gün Email:ReminderTime'dan sonra bir kez belge kategorisi hatırlatmalarını kuyruğa yazar ve eski mailleri siler.
/// Uygulama tek sunucuda çalışır (birden çok sunucuda kuyruk kilidi gerekir, bkz. K-103).
/// </summary>
public sealed class EmailBackgroundService(
    IServiceScopeFactory scopes,
    IAppClock clock,
    TimeProvider time,
    IOptions<EmailOptions> options,
    ILogger<EmailBackgroundService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(10);
    private DateOnly? _lastDailyRun;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled)
        {
            logger.LogInformation("Mail gönderimi kapalı (Email:Enabled = false).");
            return;
        }
        if (!string.IsNullOrWhiteSpace(options.Value.TestRedirectTo))
        {
            logger.LogWarning("Mail test yönlendirmesi açık (Email:TestRedirectTo): OBİS adreslerine giden mailler test kutusuna gider.");
        }
        var perTick = Math.Max(1, options.Value.MaxPerMinute * (int)Interval.TotalSeconds / 60);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var dispatcher = scope.ServiceProvider.GetRequiredService<IEmailDispatcher>();
                if (IsDailyRunDue())
                {
                    var queued = await dispatcher.QueueDueRemindersAsync(stoppingToken);
                    var deleted = await dispatcher.DeleteExpiredAsync(stoppingToken);
                    _lastDailyRun = clock.Today;
                    logger.LogInformation("Belge hatırlatması: {Queued} mail kuyruğa yazıldı; {Deleted} eski mail silindi.", queued, deleted);
                }
                await dispatcher.DispatchPendingAsync(perTick, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Mail görevi hata verdi; bir sonraki turda yeniden denenecek.");
            }
            await Task.Delay(Interval, time, stoppingToken);
        }
    }

    private bool IsDailyRunDue()
    {
        if (_lastDailyRun == clock.Today)
        {
            return false;
        }
        var at = TimeOnly.TryParse(options.Value.ReminderTime, out var t) ? t : new TimeOnly(9, 0);
        return TimeOnly.FromDateTime(clock.LocalNow) >= at;
    }
}
