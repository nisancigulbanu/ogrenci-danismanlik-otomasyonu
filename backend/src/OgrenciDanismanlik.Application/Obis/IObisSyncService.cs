using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Obis;

/// <summary>OBİS verisini yerel veritabanına aktarır (rapor 8.6).</summary>
public interface IObisSyncService
{
    /// <param name="trigger">Çalışmayı neyin başlattığı; çalışma kaydına yazılır.</param>
    /// <param name="triggeredByUserId">Elle çalıştırmada kullanıcının kimliği.</param>
    /// <param name="notify">false: ilk kurulum senkronizasyonu; danışman değişikliği ve uyarı bildirimi üretilmez.</param>
    Task<ObisSyncResult> RunAsync(
        SyncTrigger trigger = SyncTrigger.Scheduled, string? triggeredByUserId = null, bool notify = true,
        CancellationToken cancellationToken = default);
}

public sealed record ObisSyncResult(bool Succeeded, int Inserted, int Updated, int Deactivated, string? ErrorMessage);

/// <summary>
/// Senkronizasyonun tek seferde bir kez çalışmasını sağlar (gece görevi ve elle başlatma aynı kilidi kullanır) ve
/// zamanlama bilgisini taşır. Tek sunucu varsayımıyla bellek içi kilit kullanılır.
/// </summary>
public interface ISyncRunner
{
    bool IsRunning { get; }

    /// <summary>Gece görevi açıksa bir sonraki çalışma (UTC); kapalıysa boş.</summary>
    DateTime? NextScheduledRunUtc { get; }

    bool ScheduleEnabled { get; }

    /// <summary>Veri kaynağının adı, ör. "Fake".</summary>
    string Source { get; }

    /// <summary>Boştaysa çalışmayı arka planda başlatır ve true döner; zaten çalışıyorsa false.</summary>
    bool TryStart(SyncTrigger trigger, string? triggeredByUserId);
}
