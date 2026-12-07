using OgrenciDanismanlik.Domain.Common;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Domain.Entities;

/// <summary>
/// Danışmanın kendi mail şablonu (8.7). Hazır şablonlar veritabanında değil koddadır (değiştirilemez).
/// Konu ve metin işlem kaydına yazılmaz (maskeli).
/// </summary>
[AuditMasked]
public class EmailTemplate : IAuditedEntity
{
    public int Id { get; set; }
    public int AdvisorId { get; set; }
    public required string Name { get; set; }
    public required string Subject { get; set; }
    public required string Body { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public Advisor Advisor { get; set; } = null!;
}

/// <summary>
/// Bir mail gönderimi (8.7): danışmanın bir kerede gönderdiği mail ya da otomatik bir hatırlatma. Her alıcı için ayrı bir
/// <see cref="EmailMessage"/> oluşur. Konu ve metin alanlarla ({ad} …) yazıldığı haliyle saklanır.
/// İşlem kaydına ayrıca yazılır (EmailSent; metin olmadan), bu yüzden IAuditedEntity değildir.
/// </summary>
public class EmailBatch
{
    public int Id { get; set; }
    public EmailKind Kind { get; set; }

    /// <summary>Gönderen danışman; otomatik hatırlatmada kategorinin danışmanı.</summary>
    public int AdvisorId { get; set; }

    /// <summary>Hazır şablon anahtarı ("builtin:...") ya da danışman şablonunun Id'si; şablonsuz yazıldıysa boş.</summary>
    public string? TemplateKey { get; set; }
    public required string Subject { get; set; }
    public required string Body { get; set; }
    public EmailAddressChoice AddressChoice { get; set; }

    /// <summary>Son gün hatırlatmasında kategori (aynı kategoriye ikinci hatırlatma gitmesin diye).</summary>
    public int? DocumentCategoryId { get; set; }

    public DateTime CreatedAt { get; set; }

    public Advisor Advisor { get; set; } = null!;
    public DocumentCategory? DocumentCategory { get; set; }
    public ICollection<EmailMessage> Messages { get; set; } = [];
}

/// <summary>
/// Tek bir alıcıya giden mail; gönderim kuyruğu da bu tablodur. Arka plan görevi "Bekliyor" olanları sırayla gönderir,
/// başarısız olanı birkaç kez yeniden dener. Konu ve metin öğrenciye göre doldurulmuş haliyle saklanır.
/// </summary>
public class EmailMessage
{
    public int Id { get; set; }
    public int EmailBatchId { get; set; }
    public int StudentId { get; set; }
    public required string ToAddress { get; set; }

    /// <summary>Adresin kaynağı: okul (OBİS), kişisel (bilgi formu) ya da danışmanın elle girdiği (alıcı listesinde gösterilir).</summary>
    public EmailAddressSource AddressSource { get; set; }

    public required string Subject { get; set; }
    public required string Body { get; set; }
    public EmailStatus Status { get; set; }
    public int Attempts { get; set; }

    /// <summary>Bir sonraki deneme zamanı (UTC); yeniden denemede ileri atılır.</summary>
    public DateTime NextAttemptAt { get; set; }

    /// <summary>Son hatanın kısa açıklaması (sunucu adresi ve şifre içermez).</summary>
    public string? LastError { get; set; }
    public DateTime? SentAt { get; set; }

    public EmailBatch Batch { get; set; } = null!;
    public Student Student { get; set; } = null!;
}
