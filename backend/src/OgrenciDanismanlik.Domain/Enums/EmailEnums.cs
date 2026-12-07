namespace OgrenciDanismanlik.Domain.Enums;

/// <summary>Mail gönderiminin türü (8.7).</summary>
public enum EmailKind
{
    /// <summary>Danışmanın yazdığı mail (tek öğrenci ya da filtreli liste).</summary>
    Manual,

    /// <summary>Belge kategorisinin son günü yaklaşınca yüklemeyenlere giden otomatik hatırlatma.</summary>
    DeadlineReminder
}

/// <summary>Öğrencinin hangi adresine gönderileceği (8.7; danışman gönderirken seçer).</summary>
public enum EmailAddressChoice
{
    /// <summary>OBİS'teki kurumsal (okul) adresi.</summary>
    School,

    /// <summary>Gönderilmiş bilgi formundaki kişisel adres; yoksa okul adresi.</summary>
    Personal,

    /// <summary>İkisi birden (kişisel adres yoksa yalnızca okul adresi).</summary>
    Both
}

/// <summary>Tek bir mailin gönderim durumu.</summary>
public enum EmailStatus
{
    Pending,
    Sent,
    Failed
}
