namespace OgrenciDanismanlik.Application.Obis;

/// <summary>OBİS verisini yerel veritabanına aktarır (rapor 8.6).</summary>
public interface IObisSyncService
{
    /// <param name="notify">false: ilk kurulum senkronizasyonu; danışman değişikliği ve uyarı bildirimi üretilmez.</param>
    Task<ObisSyncResult> RunAsync(bool notify = true, CancellationToken cancellationToken = default);
}

public sealed record ObisSyncResult(bool Succeeded, int Inserted, int Updated, int Deactivated, string? ErrorMessage);
