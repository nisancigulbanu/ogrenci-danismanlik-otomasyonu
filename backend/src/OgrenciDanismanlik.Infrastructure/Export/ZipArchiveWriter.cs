using System.IO.Compression;
using OgrenciDanismanlik.Application.Archive;

namespace OgrenciDanismanlik.Infrastructure.Export;

/// <summary>Arşiv girdilerinden bellekte ZIP paketi üretir.</summary>
public sealed class ZipArchiveWriter : IZipArchiveWriter
{
    public byte[] Write(IReadOnlyList<ZipArchiveEntryData> entries)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var item in entries)
            {
                var path = item.RelativePath.Replace('\\', '/').TrimStart('/');
                var entry = archive.CreateEntry(path, CompressionLevel.Optimal);
                using var entryStream = entry.Open();
                entryStream.Write(item.Content, 0, item.Content.Length);
            }
        }
        return stream.ToArray();
    }
}
