using OgrenciDanismanlik.Domain.Common;

namespace OgrenciDanismanlik.Domain.Entities;

/// <summary>
/// Öğrencinin bilgi formu fotoğrafı (5.6). Dosya diskte (CLAUDE.md ilke 8), burada yalnızca meta bilgi var.
/// Her öğrencinin en fazla bir fotoğrafı olur (birincil anahtar = StudentId); yenisi yüklenince eski dosya silinir.
/// Dosya herkese açık bir klasörden sunulmaz; yalnızca yetki denetimi yapan uçlardan okunur.
/// </summary>
public class StudentPhoto : IAuditedEntity
{
    public int StudentId { get; set; }

    /// <summary>Diskteki adı (sunucu üretir; öğrencinin dosya adı hiç kullanılmaz).</summary>
    public required string StoredName { get; set; }

    /// <summary>İçerikten (dosya imzası) belirlenen tür: image/jpeg veya image/png.</summary>
    public required string ContentType { get; set; }

    public long SizeBytes { get; set; }
    public DateTime UploadedAt { get; set; }

    public Student Student { get; set; } = null!;
}
