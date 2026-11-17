namespace OgrenciDanismanlik.Application.Obis;

/// <summary>OBİS verisini yerel veritabanına aktarır (rapor 8.6).</summary>
public interface IObisSyncService
{
    Task<ObisSyncResult> RunAsync(CancellationToken cancellationToken = default);
}

public sealed record ObisSyncResult(bool Succeeded, int Inserted, int Updated, int Deactivated, string? ErrorMessage);
