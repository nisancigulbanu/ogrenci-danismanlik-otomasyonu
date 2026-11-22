using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OgrenciDanismanlik.Application.Obis;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Infrastructure.Obis;

/// <summary>
/// Senkronizasyonu tek seferde bir kez çalıştırır: gece görevi ve sistem yöneticisinin "Şimdi çalıştır" düğmesi aynı
/// kilidi kullanır. Kilit bellek içidir; uygulama tek sunucuda çalıştığı sürece yeterlidir (birden çok sunucuda
/// veritabanı kilidi gerekir). Her çalışma kendi DI scope'unda (kendi DbContext'iyle) yürür.
/// </summary>
public sealed class ObisSyncRunner(IServiceScopeFactory scopes, IOptions<ObisOptions> options, ILogger<ObisSyncRunner> logger)
    : ISyncRunner
{
    private readonly SemaphoreSlim gate = new(1, 1);

    public bool IsRunning => gate.CurrentCount == 0;

    public DateTime? NextScheduledRunUtc { get; set; }

    public bool ScheduleEnabled => options.Value.NightlySync.Enabled;

    public string Source => options.Value.Source;

    public bool TryStart(SyncTrigger trigger, string? triggeredByUserId)
    {
        if (!gate.Wait(0))
        {
            return false;
        }
        // İstek bitince iptal edilmesin diye isteğin CancellationToken'ı kullanılmaz
        _ = Task.Run(async () =>
        {
            try
            {
                await RunLockedAsync(trigger, triggeredByUserId, CancellationToken.None);
            }
            finally
            {
                gate.Release();
            }
        });
        return true;
    }

    /// <summary>Gece görevi için: kilit boşalana kadar bekler, sonra çalıştırır ve bitmesini bekler.</summary>
    public async Task RunAsync(SyncTrigger trigger, CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            await RunLockedAsync(trigger, null, cancellationToken);
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task RunLockedAsync(SyncTrigger trigger, string? triggeredByUserId, CancellationToken cancellationToken)
    {
        try
        {
            using var scope = scopes.CreateScope();
            var result = await scope.ServiceProvider.GetRequiredService<IObisSyncService>()
                .RunAsync(trigger, triggeredByUserId, notify: true, cancellationToken);
            logger.LogInformation("OBİS senkronizasyonu ({Trigger}) bitti: {Result}.", trigger, result.Succeeded ? "başarılı" : "başarısız");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // RunAsync hataları kendisi kaydeder; buraya yalnızca beklenmeyen (ör. veritabanına ulaşılamadı) hatalar düşer
            logger.LogError(ex, "OBİS senkronizasyonu ({Trigger}) beklenmeyen bir hatayla sonlandı.", trigger);
        }
    }
}
