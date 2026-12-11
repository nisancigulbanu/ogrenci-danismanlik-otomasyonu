using OgrenciDanismanlik.Domain.Common;

namespace OgrenciDanismanlik.Domain.Entities;

/// <summary>
/// OBİS servisine bağlantı ayarları (tek satır, Id = 1). Bölüm başkanı ve sistem yöneticisi panelden değiştirir; canlıya
/// geçişte adres kodda ya da yalnızca ayar dosyasında kalmasın diye veritabanında tutulur. Kayıt yoksa ayar dosyasındaki
/// (appsettings "Obis") değerler geçerlidir. Değişiklikler audit log'a yazılır; API anahtarının değeri yazılmaz.
/// </summary>
public class ObisConnectionSettings : IAuditedEntity
{
    public const int SingletonId = 1;

    public int Id { get; set; } = SingletonId;

    /// <summary>Servisin kök adresi, ör. https://tf.selcuk.edu.tr/api. Sunucu, ayar dosyasındaki izinli listede olmalıdır.</summary>
    public string BaseUrl { get; set; } = "";

    /// <summary>Servis anahtarı ("X-Api-Key"), Data Protection ile şifreli. Boşsa anahtar gönderilmez. Hiçbir uçtan geri verilmez.</summary>
    [AuditMasked]
    public string? ApiKeyProtected { get; set; }

    /// <summary>Verisi çekilecek 6 haneli birim kodları, virgülle ayrılmış (ör. "033001,033002").</summary>
    public string DepartmentCodes { get; set; } = "";

    /// <summary>Senkronizasyonda iki istek arasındaki bekleme (ms).</summary>
    public int RequestDelayMilliseconds { get; set; }

    /// <summary>Tek isteğin zaman aşımı (sn).</summary>
    public int TimeoutSeconds { get; set; }

    public DateTime UpdatedAt { get; set; }

    /// <summary>Son değiştirenin görünen adı (ör. "Prof. Dr. Onur Ekinci").</summary>
    public string UpdatedByName { get; set; } = "";
}
