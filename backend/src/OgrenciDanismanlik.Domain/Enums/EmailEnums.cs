namespace OgrenciDanismanlik.Domain.Enums;

/// <summary>Mail gönderiminin türü (8.7).</summary>
public enum EmailKind
{
    /// <summary>Danışmanın yazdığı mail (tek öğrenci ya da filtreli liste).</summary>
    Manual,

    /// <summary>Belge kategorisinin son günü yaklaşınca yüklemeyenlere giden otomatik hatırlatma.</summary>
    DeadlineReminder,

    /// <summary>
    /// Öğrencinin aktif danışmanına yazdığı mail (8.8). Gönderimin danışmanı alıcıdır; tek mesajın öğrencisi gönderendir,
    /// adresi danışmanın kurumsal adresidir.
    /// </summary>
    StudentToAdvisor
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

/// <summary>Bir mailin gittiği adresin kaynağı (8.8).</summary>
public enum EmailAddressSource
{
    /// <summary>OBİS'teki kurumsal adres (öğrencinin okul adresi ya da danışmanın adresi).</summary>
    School,

    /// <summary>Öğrencinin gönderdiği bilgi formundaki kişisel adres.</summary>
    Personal,

    /// <summary>Danışmanın tek öğrenciye yazarken elle girdiği adres (kayıtlı adreslerden biri değil).</summary>
    Manual
}

/// <summary>Tek bir mailin gönderim durumu.</summary>
public enum EmailStatus
{
    Pending,
    Sent,
    Failed
}
