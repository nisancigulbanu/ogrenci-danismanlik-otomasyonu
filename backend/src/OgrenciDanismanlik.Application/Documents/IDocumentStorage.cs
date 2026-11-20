namespace OgrenciDanismanlik.Application.Documents;

/// <summary>
/// Belge dosyalarının saklandığı yer (CLAUDE.md ilke 8: dosyalar diskte, veritabanında yalnızca meta bilgi).
/// Uygulaması Infrastructure'dadır (LocalDocumentStorage). Dosya adı her zaman depolama tarafından üretilir.
/// </summary>
public interface IDocumentStorage
{
    /// <summary>İçeriği kaydeder; üretilen adı ve yazılan bayt sayısını döner.</summary>
    Task<(string StoredName, long BytesWritten)> SaveAsync(Stream content, CancellationToken cancellationToken = default);

    /// <summary>Dosyayı okumak için açar; dosya yoksa null.</summary>
    Stream? OpenRead(string storedName);

    /// <summary>Dosyayı siler; yoksa sessizce geçer.</summary>
    void Delete(string storedName);
}

/// <summary>appsettings.json içindeki "Documents" bölümü.</summary>
public class DocumentOptions
{
    public const string SectionName = "Documents";

    /// <summary>Dosyaların saklandığı klasör; göreli ise uygulamanın içerik köküne göre.</summary>
    public string StoragePath { get; set; } = "uploads";
}
