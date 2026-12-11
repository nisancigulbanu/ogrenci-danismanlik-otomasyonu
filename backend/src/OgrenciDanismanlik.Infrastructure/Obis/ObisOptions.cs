using OgrenciDanismanlik.Application.Obis;

namespace OgrenciDanismanlik.Infrastructure.Obis;

/// <summary>appsettings.json içindeki "Obis" bölümü.</summary>
public class ObisOptions
{
    public const string SectionName = "Obis";

    /// <summary>
    /// Veri kaynağı: "Http" (OBİS web servisi; geliştirmede ayrı çalışan sahte OBİS servisi, ObisMock) veya
    /// "Fake" (aynı sahte veri uygulamanın içinde üretilir; servis gerektirmeyen testler için).
    /// </summary>
    public string Source { get; set; } = "Fake";

    /// <summary>Sistemde tanımlı bölümler: verisi OBİS'ten çekilecek 6 haneli bölüm kodları (ör. 331100).</summary>
    public List<string> DepartmentCodes { get; set; } = [];

    /// <summary>Bölüm başkanını elle belirleme: birim kodu → başkanın e-postası (ya da "@" öncesi). Boşsa başkan servisin "ayarlar" ucundan gelir.</summary>
    public Dictionary<string, string> DepartmentHeads { get; set; } = [];

    /// <summary>Danışman ve bölüm başkanı e-posta alan adı (ör. selcuk.edu.tr). Boşsa alan adı denetlenmez.</summary>
    public string? StaffEmailDomain { get; set; }

    /// <summary>Öğrenci e-posta alan adı (ör. ogr.selcuk.edu.tr). Boşsa alan adı denetlenmez.</summary>
    public string? StudentEmailDomain { get; set; }

    public HttpSourceOptions Http { get; set; } = new();

    /// <summary>
    /// Panelden (OBİS bağlantısı) girilebilecek servis sunucuları, ör. tf.selcuk.edu.tr. Giriş şifreleri OBİS adresine
    /// gönderildiği için panelden yalnızca bu sunuculara geçilebilir; yeni sunucu kod değişmeden bu listeye eklenir.
    /// </summary>
    public List<string> AllowedHosts { get; set; } = [];

    /// <summary>Uygulama açılırken öğrenci tablosu boşsa senkronizasyonu bir kez çalıştırır (geliştirme ortamı için).</summary>
    public bool SyncOnStartup { get; set; }

    public NightlySyncOptions NightlySync { get; set; } = new();

    public FakeSourceOptions Fake { get; set; } = new();

    /// <summary>"Obis:SourceSwitch": geliştirmede giriş ekranından sahte OBİS / okul test servisi seçimi (7.2).</summary>
    public ObisSourceSwitchOptions SourceSwitch { get; set; } = new();

    /// <summary>İki alan adı da tanımlıysa doğrulamada kullanılacak değer; değilse null (alan adı denetlenmez).</summary>
    public ObisEmailDomains? GetEmailDomains() =>
        string.IsNullOrWhiteSpace(StaffEmailDomain) || string.IsNullOrWhiteSpace(StudentEmailDomain)
            ? null
            : new ObisEmailDomains(StaffEmailDomain.Trim(), StudentEmailDomain.Trim());
}

/// <summary>"Obis:Http": OBİS web servisi bağlantısı.</summary>
public class HttpSourceOptions
{
    /// <summary>
    /// Servisin kök adresi. Geliştirmede sahte OBİS servisi (http://localhost:5250/testapi), okulun test servisi için
    /// https://tf.selcuk.edu.tr/testapi. Uç yolları bu adrese eklenir (birim/..., danisman/..., hesap/dogrula).
    /// </summary>
    public string? BaseUrl { get; set; }

    /// <summary>Servis anahtarı ("X-Api-Key" başlığı). Gizlidir: user-secrets veya ortam değişkeninde tutulur.</summary>
    public string? ApiKey { get; set; }

    public int TimeoutSeconds { get; set; } = 30;

    /// <summary>
    /// Senkronizasyonda iki istek arasında beklenecek süre (ms). İstekler zaten sırayla gider; okul sunucusunu yormamak
    /// (ve engellenmemek) için gerçek servise bağlanırken boşluk bırakılır. Sahte servis için 0 olabilir.
    /// </summary>
    public int RequestDelayMilliseconds { get; set; } = 250;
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

    /// <summary>Uygulama içi sahte kimlik doğrulamanın kabul ettiği tek şifre (yalnızca testler). Boşsa hiçbir giriş kabul edilmez.</summary>
    public string? Password { get; set; }
}
