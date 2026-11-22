namespace OgrenciDanismanlik.Infrastructure.Obis;

/// <summary>appsettings.json içindeki "Obis" bölümü.</summary>
public class ObisOptions
{
    public const string SectionName = "Obis";

    /// <summary>Veri kaynağı. Şimdilik yalnızca "Fake"; Bilgi İşlem erişimi gelince yenisi eklenir.</summary>
    public string Source { get; set; } = "Fake";

    /// <summary>Uygulama açılırken öğrenci tablosu boşsa senkronizasyonu bir kez çalıştırır (geliştirme ortamı için).</summary>
    public bool SyncOnStartup { get; set; }

    public NightlySyncOptions NightlySync { get; set; } = new();

    public FakeSourceOptions Fake { get; set; } = new();
}

/// <summary>"Obis:NightlySync": gece senkronizasyon görevi (rapor 8.6 adım 1).</summary>
public class NightlySyncOptions
{
    public bool Enabled { get; set; } = true;

    /// <summary>Uygulamanın saat dilimine göre çalışma saati, "SS:dd".</summary>
    public TimeOnly Time { get; set; } = new(2, 0);
}

/// <summary>"Obis:Fake": yalnızca sahte kaynakla geliştirme ve deneme için.</summary>
public class FakeSourceOptions
{
    /// <summary>Doluysa sahte kaynak bu mesajla hata verir (hata bildirimini uçtan uca göstermek için). Üretimde kullanılmaz.</summary>
    public string? FailWith { get; set; }
}
