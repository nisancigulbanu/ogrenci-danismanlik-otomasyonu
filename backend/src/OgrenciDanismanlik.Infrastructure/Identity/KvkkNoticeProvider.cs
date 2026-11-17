using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using OgrenciDanismanlik.Application.Auth;

namespace OgrenciDanismanlik.Infrastructure.Identity;

/// <summary>appsettings.json içindeki "Kvkk" bölümü.</summary>
public class KvkkOptions
{
    public const string SectionName = "Kvkk";

    /// <summary>Metin değiştirildiğinde artırılır; tüm kullanıcılardan yeniden onay istenir.</summary>
    public string NoticeVersion { get; set; } = "1.0";

    /// <summary>Uygulama kök dizinine göre metin dosyasının yolu.</summary>
    public string NoticeFile { get; set; } = "Content/kvkk-aydinlatma.md";
}

/// <summary>KVKK aydınlatma metnini dosyadan bir kez okuyup bellekte tutar.</summary>
public class KvkkNoticeProvider(IOptions<KvkkOptions> options, IHostEnvironment environment) : IKvkkNoticeProvider
{
    private readonly Lazy<KvkkNotice> _notice = new(() =>
    {
        var path = Path.Combine(environment.ContentRootPath, options.Value.NoticeFile);
        return new KvkkNotice(options.Value.NoticeVersion, File.ReadAllText(path));
    });

    public KvkkNotice GetNotice() => _notice.Value;
}
