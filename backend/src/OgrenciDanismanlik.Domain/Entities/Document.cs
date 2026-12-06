using OgrenciDanismanlik.Domain.Common;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Domain.Entities;

/// <summary>
/// Öğrencinin danışmanına ilettiği belge (rapor F10, Senaryo 4). Dosyanın kendisi sunucu diskinde tutulur;
/// burada yalnızca meta bilgi saklanır. Belge öğrenciye aittir: o anki aktif danışman tüm geçmişi görür.
/// </summary>
public class Document : IAuditedEntity
{
    public int Id { get; set; }
    public int StudentId { get; set; }

    /// <summary>"Düzeltme istendi" denen belgenin yerine gönderilen sürümse, önceki belge.</summary>
    public int? ReplacesDocumentId { get; set; }

    public DocumentType Type { get; set; }

    /// <summary>Danışmanın açtığı kategoriye yüklendiyse (Type = Category) o kategori (8.6).</summary>
    public int? DocumentCategoryId { get; set; }

    // Serbest metinler ve dosya adı kişisel bilgi içerebilir; audit log'a içerikleri yazılmaz
    [AuditMasked]
    public string? Description { get; set; }

    /// <summary>İndirmede gösterilen ad (yalnızca ad; yol içermez).</summary>
    [AuditMasked]
    public required string OriginalFileName { get; set; }

    /// <summary>Diskteki ad: sunucuda üretilen GUID, uzantısız. İstemcinin verdiği ad diske hiç gitmez.</summary>
    public required string StoredFileName { get; set; }

    /// <summary>Dosya imzasından tespit edilen içerik türü (application/pdf, image/jpeg, image/png).</summary>
    public required string ContentType { get; set; }

    public long SizeBytes { get; set; }

    public DocumentStatus Status { get; set; }

    /// <summary>Danışmanın notu; "düzeltme istendi" için zorunludur.</summary>
    [AuditMasked]
    public string? ReviewNote { get; set; }

    public int? ReviewedByAdvisorId { get; set; }
    public DateTime? ReviewedAt { get; set; }

    public DateTime UploadedAt { get; set; }

    public byte[] RowVersion { get; set; } = [];

    public Student Student { get; set; } = null!;
    public Document? ReplacesDocument { get; set; }
    public Advisor? ReviewedByAdvisor { get; set; }
    public DocumentCategory? DocumentCategory { get; set; }
}
