namespace OgrenciDanismanlik.Domain.Entities;

/// <summary>OBİS senkronizasyonunun her çalışmasının kaydı. Ekranlardaki "son güncelleme" bilgisi buradan gelir.</summary>
public class SyncRun
{
    public int Id { get; set; }

    /// <summary>Veri kaynağı adı, örn. "Fake" veya ileride "ObisApi".</summary>
    public required string Source { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime FinishedAt { get; set; }
    public bool Succeeded { get; set; }
    public int Inserted { get; set; }
    public int Updated { get; set; }
    public int Deactivated { get; set; }
    public string? ErrorMessage { get; set; }
}
