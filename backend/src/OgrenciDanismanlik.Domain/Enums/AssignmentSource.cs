namespace OgrenciDanismanlik.Domain.Enums;

/// <summary>Danışman atamasının nereden geldiği.</summary>
public enum AssignmentSource
{
    /// <summary>OBİS senkronizasyonu. 6.2'den beri tek kaynak budur.</summary>
    Obis,

    /// <summary>6.2 öncesinde bölüm yetkilisinin elle yaptığı atama; yalnızca geçmiş kayıtlarda görünür, yenisi açılmaz.</summary>
    Manual
}
