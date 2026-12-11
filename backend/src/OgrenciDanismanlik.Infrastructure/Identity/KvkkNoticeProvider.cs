using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using OgrenciDanismanlik.Application.Auth;

namespace OgrenciDanismanlik.Infrastructure.Identity;

/// <summary>appsettings.json içindeki "Kvkk" bölümü.</summary>
public class KvkkOptions
{
    public const string SectionName = "Kvkk";

    /// <summary>Metinlerden biri değiştirildiğinde artırılır; tüm kullanıcılardan yeniden onay istenir.</summary>
    public string NoticeVersion { get; set; } = "1.0";

    /// <summary>Uygulama kök dizinine göre metin dosyalarının yolları (9.3: dört ayrı metin).</summary>
    public string NoticeFile { get; set; } = "Content/kvkk-aydinlatma.md";
    public string ExplicitConsentFile { get; set; } = "Content/kvkk-acik-riza.md";
    public string StaffConfidentialityFile { get; set; } = "Content/kvkk-gizlilik-taahhudu.md";
    public string CookiesFile { get; set; } = "Content/kvkk-cerez.md";
}

/// <summary>KVKK metinlerini dosyadan bir kez okuyup bellekte tutar.</summary>
public class KvkkNoticeProvider(IOptions<KvkkOptions> options, IHostEnvironment environment) : IKvkkNoticeProvider
{
    private readonly Lazy<KvkkDocuments> _documents = new(() =>
    {
        var o = options.Value;
        KvkkDocument Read(string file)
        {
            var content = File.ReadAllText(Path.Combine(environment.ContentRootPath, file));
            // Başlık: ilk "# " satırı
            var title = content.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.StartsWith("# "))?[2..] ?? file;
            return new KvkkDocument(title, content);
        }

        return new KvkkDocuments(o.NoticeVersion, Read(o.NoticeFile), Read(o.ExplicitConsentFile),
            Read(o.StaffConfidentialityFile), Read(o.CookiesFile), KvkkConsentRules.StudentItems, KvkkConsentRules.StaffItems);
    });

    public KvkkNotice GetNotice() => new(_documents.Value.Version, _documents.Value.Notice.Content);

    public KvkkDocuments GetDocuments() => _documents.Value;
}
