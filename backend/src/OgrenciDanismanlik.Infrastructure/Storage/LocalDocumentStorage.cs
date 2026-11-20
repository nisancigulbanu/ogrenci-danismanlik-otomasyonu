using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using OgrenciDanismanlik.Application.Documents;

namespace OgrenciDanismanlik.Infrastructure.Storage;

/// <summary>
/// Belgeleri sunucunun dosya sisteminde saklar (Documents:StoragePath, varsayılan içerik kökünde "uploads").
/// Dosya adı her zaman burada üretilen GUID'dir; istemcinin verdiği ad diske gitmediği için yol geçişi (../) mümkün değildir.
/// Dosyalar uzantısız saklanır; içerik türü veritabanındaki meta bilgiden gelir.
/// </summary>
public sealed class LocalDocumentStorage : IDocumentStorage
{
    private readonly string root;

    public LocalDocumentStorage(IOptions<DocumentOptions> options, IHostEnvironment environment)
    {
        var path = options.Value.StoragePath;
        root = Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(environment.ContentRootPath, path));
        Directory.CreateDirectory(root);
    }

    public async Task<(string StoredName, long BytesWritten)> SaveAsync(Stream content, CancellationToken cancellationToken = default)
    {
        var name = Guid.NewGuid().ToString("N");
        var path = PathOf(name);
        try
        {
            await using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true);
            await content.CopyToAsync(file, cancellationToken);
            return (name, file.Length);
        }
        catch
        {
            File.Delete(path);
            throw;
        }
    }

    public Stream? OpenRead(string storedName)
    {
        var path = PathOf(storedName);
        return File.Exists(path) ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true) : null;
    }

    public void Delete(string storedName) => File.Delete(PathOf(storedName));

    /// <summary>Yalnızca 32 karakterlik onaltılık (GUID "N") adlar kabul edilir; başka bir ad gelirse hata.</summary>
    private string PathOf(string storedName)
    {
        if (storedName.Length != 32 || !storedName.All(Uri.IsHexDigit))
        {
            throw new ArgumentException("Geçersiz belge dosyası adı.", nameof(storedName));
        }
        return Path.Combine(root, storedName);
    }
}
