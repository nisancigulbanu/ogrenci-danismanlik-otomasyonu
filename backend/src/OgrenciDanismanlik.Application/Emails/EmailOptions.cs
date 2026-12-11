namespace OgrenciDanismanlik.Application.Emails;

/// <summary>
/// appsettings.json içindeki "Email" bölümü (8.7). SMTP şifresi repoya girmez: user-secrets ya da ortam değişkeni
/// (Email__Smtp__Password). Enabled false iken mail gönderilmez, arka plan görevi çalışmaz.
/// </summary>
public class EmailOptions
{
    public const string SectionName = "Email";

    public bool Enabled { get; set; }

    /// <summary>Gönderen adres (sistem adresi); "Yanıtla" danışmanın kurumsal adresine gider.</summary>
    public string FromAddress { get; set; } = "";
    public string FromName { get; set; } = "Öğrenci Danışmanlık Sistemi";

    /// <summary>Sunucuyu zorlamamak için dakikada en çok gönderilecek mail.</summary>
    public int MaxPerMinute { get; set; } = 60;

    /// <summary>Belge kategorisinin son gününden kaç gün önce yüklemeyenlere hatırlatma gider.</summary>
    public int ReminderDaysBefore { get; set; } = 2;

    /// <summary>Hatırlatma kontrolünün yapıldığı saat (uygulamanın saat dilimi, SS:dd).</summary>
    public string ReminderTime { get; set; } = "09:00";

    /// <summary>Gönderilmiş / gönderilemedi maillerin saklanma süresi (gün); gece görevi siler.</summary>
    public int RetentionDays { get; set; } = 365;

    /// <summary>
    /// Test yönlendirmesi (8.8; yalnızca geliştirme ve sunum). Doluysa OBİS'ten gelen adreslere (öğrencinin okul adresi,
    /// danışmanın kurumsal adresi) giden mailler bu adrese gider; konuya asıl alıcı yazılır. Kişinin kendi yazdığı kişisel
    /// adres yönlendirilmez. Sahte OBİS'teki adresler gerçek alan adındadır (ogr.selcuk.edu.tr); gerçek SMTP ile
    /// denerken gerçek kişilere mail gitmesin diye kullanılır. Canlıda boş bırakılır.
    /// </summary>
    public string? TestRedirectTo { get; set; }

    public SmtpOptions Smtp { get; set; } = new();
}

public class SmtpOptions
{
    public string Host { get; set; } = "";
    public int Port { get; set; } = 587;

    /// <summary>None (yerel Mailpit), StartTls (587) ya da SslOnConnect (465).</summary>
    public string Security { get; set; } = "StartTls";
    public string? UserName { get; set; }
    public string? Password { get; set; }
    public int TimeoutSeconds { get; set; } = 30;
}

/// <summary>Gönderilecek tek bir mail (düz metin).</summary>
public sealed record EmailEnvelope(string To, string? ReplyTo, string? ReplyToName, string Subject, string Body);

/// <summary>Maili gönderir (SMTP; testlerde bellek içi sahte gönderici). Hata durumunda istisna fırlatır.</summary>
public interface IEmailSender
{
    Task SendAsync(EmailEnvelope envelope, CancellationToken cancellationToken = default);
}
