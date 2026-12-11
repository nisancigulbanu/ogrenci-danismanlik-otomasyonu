using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Emails;

/// <summary>Mail ayarı: arayüz düğmeleri ve alan listesi için.</summary>
public sealed record EmailStatusInfo(bool Enabled, int MaxRecipients, int SubjectMaxLength, int BodyMaxLength,
    IReadOnlyList<EmailPlaceholder> Placeholders);

public sealed record EmailPlaceholder(string Key, string Label);

/// <summary>Şablon (hazır ya da danışmanın). Hazır şablonda Id boş, BuiltIn true.</summary>
public sealed record EmailTemplateItem(string Key, int? Id, string Name, string Subject, string Body, bool BuiltIn, DateTime? UpdatedAt);

public sealed record EmailTemplateRequest(string Name, string Subject, string Body);

/// <summary>
/// Mail yazma isteği. StudentIds verilirse yalnızca bu öğrencilere; verilmezse öğrenci listesi filtrelerine (sorgu
/// parametreleri) uyan öğrencilere gider. TemplateKey yalnızca kayıt içindir (metin her zaman istekten alınır).
/// ManualAddress (8.8) yalnızca tek öğrenciye yazarken verilir: mail yalnızca bu adrese gider, AddressChoice kullanılmaz.
/// </summary>
public sealed record EmailComposeRequest(
    IReadOnlyList<int>? StudentIds, string Subject, string Body, EmailAddressChoice AddressChoice, string? TemplateKey = null,
    string? ManualAddress = null);

/// <summary>Alıcıların adresleri (8.8; yazma penceresinde konu ve metinden bağımsız gösterilir). Seçim kuralları EmailComposeRequest gibidir.</summary>
public sealed record EmailRecipientsRequest(IReadOnlyList<int>? StudentIds, EmailAddressChoice AddressChoice, string? ManualAddress = null);

public sealed record EmailRecipientAddress(string Address, EmailAddressSource Source);

public sealed record EmailRecipientItem(int StudentId, string StudentNumber, string FirstName, string LastName,
    IReadOnlyList<EmailRecipientAddress> Addresses);

/// <summary>Mailin gideceği öğrenciler ve her birinin adres(ler)i; kişisel adresi olmayanlar okul adresine düşer.</summary>
public sealed record EmailRecipientList(int StudentCount, int MessageCount, int MissingPersonalCount, IReadOnlyList<EmailRecipientItem> Items);

/// <summary>Gönderim öncesi özet: kaç öğrenci, kaç mail, kişisel adresi olmayanlar ve ilk öğrenci için doldurulmuş örnek.</summary>
public sealed record EmailPreview(int StudentCount, int MessageCount, int MissingPersonalCount,
    string SampleStudentName, string SampleSubject, string SampleBody);

/// <summary>Gönderim listesindeki satır.</summary>
public sealed record EmailBatchItem(int Id, EmailKind Kind, string Subject, EmailAddressChoice AddressChoice,
    string? CategoryName, DateTime CreatedAt, int StudentCount, int MessageCount, int SentCount, int PendingCount, int FailedCount);

/// <summary>Tek alıcıya giden mail ve durumu.</summary>
public sealed record EmailMessageItem(int Id, int StudentId, string StudentNumber, string FirstName, string LastName,
    string ToAddress, EmailAddressSource AddressSource, EmailStatus Status, int Attempts, DateTime? SentAt);

/// <summary>Gönderim ayrıntısı: alanlarıyla yazılmış metin ve alıcılar.</summary>
public sealed record EmailBatchDetail(EmailBatchItem Batch, string Body, IReadOnlyList<EmailMessageItem> Messages);

/// <summary>Öğrenci detayında gönderilen mail (danışman ve bölüm başkanı; doldurulmuş konu ve metin).</summary>
public sealed record StudentEmailItem(int Id, EmailKind Kind, string Subject, string Body, string ToAddress, EmailAddressSource AddressSource,
    EmailStatus Status, DateTime CreatedAt, DateTime? SentAt, string AdvisorName);
