namespace OgrenciDanismanlik.Domain.Enums;

/// <summary>OBİS senkronizasyonunu neyin başlattığı.</summary>
public enum SyncTrigger
{
    /// <summary>Geliştirmede boş veritabanıyla açılış.</summary>
    Startup,

    /// <summary>Gece görevi.</summary>
    Scheduled,

    /// <summary>Sistem yöneticisinin "Şimdi çalıştır" düğmesi.</summary>
    Manual
}
