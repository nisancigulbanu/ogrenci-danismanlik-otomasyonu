namespace OgrenciDanismanlik.Infrastructure.Obis;

/// <summary>appsettings.json içindeki "Obis" bölümü.</summary>
public class ObisOptions
{
    public const string SectionName = "Obis";

    /// <summary>Veri kaynağı. Şimdilik yalnızca "Fake"; Bilgi İşlem erişimi gelince yenisi eklenir.</summary>
    public string Source { get; set; } = "Fake";

    /// <summary>Uygulama açılırken öğrenci tablosu boşsa senkronizasyonu bir kez çalıştırır (geliştirme ortamı için).</summary>
    public bool SyncOnStartup { get; set; }
}
