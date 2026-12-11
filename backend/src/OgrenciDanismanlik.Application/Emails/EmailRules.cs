using System.Text.RegularExpressions;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Emails;

/// <summary>Bir alıcının maile doldurulacak bilgileri.</summary>
public sealed record EmailFields(
    string FirstName,
    string LastName,
    string StudentNumber,
    string AdvisorName,
    string DepartmentName,
    int FormFilledPercent = 0,
    int FormEmptyPercent = 100);

/// <summary>Mail kuralları (8.7): sınırlar, alan doldurma, adres seçimi, hatırlatma zamanı, yeniden deneme. Saf fonksiyonlar.</summary>
public static partial class EmailRules
{
    public const int SubjectMaxLength = 150;
    public const int BodyMaxLength = 5000;
    public const int TemplateNameMaxLength = 100;
    public const int MaxRecipients = 500;
    public const int MaxTemplatesPerAdvisor = 50;
    public const int MaxAttempts = 3;
    public const int AddressMaxLength = 256;
    public const int ErrorMaxLength = 300;

    /// <summary>Öğrencinin danışmana son 24 saatte gönderebileceği en çok mail (8.8; kötüye kullanıma karşı).</summary>
    public const int StudentDailyLimit = 5;

    /// <summary>Kullanılabilecek alanlar ve açıklamaları (arayüzdeki alan düğmeleri).</summary>
    public static readonly IReadOnlyList<(string Key, string Label)> Placeholders =
    [
        ("ad", "Öğrencinin adı"),
        ("soyad", "Öğrencinin soyadı"),
        ("ogrenciNo", "Öğrenci numarası"),
        ("danisman", "Danışmanın unvanı ve adı"),
        ("bolum", "Bölüm adı"),
        ("formDoluluk", "Bilgi formu doluluk oranı (ör. %70)"),
        ("formBos", "Bilgi formu eksik kalan oran (ör. %30)")
    ];

    [GeneratedRegex(@"\{([^{}\s]{1,40})\}")]
    private static partial Regex PlaceholderRegex();

    /// <summary>Konu ve metni doğrular (sınırlar, tek satır konu, bilinmeyen alan); ilk hatanın Türkçe mesajı ya da null.</summary>
    public static string? Validate(string? subject, string? body)
    {
        if (string.IsNullOrWhiteSpace(subject)) return "Mailin konusunu yazın.";
        if (subject.Trim().Length > SubjectMaxLength) return $"Konu en fazla {SubjectMaxLength} karakter olabilir.";
        if (subject.Contains('\n') || subject.Contains('\r')) return "Konu tek satır olmalı.";
        if (string.IsNullOrWhiteSpace(body)) return "Mailin metnini yazın.";
        if (body.Trim().Length > BodyMaxLength) return $"Metin en fazla {BodyMaxLength} karakter olabilir.";
        return UnknownPlaceholder(subject) ?? UnknownPlaceholder(body);
    }

    public static string? ValidateTemplateName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "Şablonun adını yazın.";
        return name.Trim().Length > TemplateNameMaxLength ? $"Şablon adı en fazla {TemplateNameMaxLength} karakter olabilir." : null;
    }

    private static string? UnknownPlaceholder(string text)
    {
        foreach (Match match in PlaceholderRegex().Matches(text))
        {
            var key = match.Groups[1].Value;
            if (!Placeholders.Any(p => p.Key == key))
            {
                return $"Bilinmeyen alan: {{{key}}}. Kullanılabilecek alanlar: {string.Join(", ", Placeholders.Select(p => "{" + p.Key + "}"))}.";
            }
        }
        return null;
    }

    /// <summary>Metindeki {ad} gibi alanları alıcının bilgileriyle doldurur.</summary>
    public static string Render(string text, EmailFields fields) =>
        PlaceholderRegex().Replace(text, m => m.Groups[1].Value switch
        {
            "ad" => fields.FirstName,
            "soyad" => fields.LastName,
            "ogrenciNo" => fields.StudentNumber,
            "danisman" => fields.AdvisorName,
            "bolum" => fields.DepartmentName,
            "formDoluluk" => $"%{fields.FormFilledPercent}",
            "formBos" => $"%{fields.FormEmptyPercent}",
            _ => m.Value
        });

    /// <summary>Danışmanın elle gönderdiği mailin altına eklenen bilgi satırı.</summary>
    public static string ManualFooter(string advisorName, string advisorEmail) =>
        $"\n\n—\nBu mail Öğrenci Danışmanlık Sistemi üzerinden {advisorName} tarafından gönderildi. "
        + $"Yanıtınız danışmanınızın adresine ({advisorEmail}) gider.";

    /// <summary>Öğrencinin danışmana yazdığı mailin altına eklenen bilgi satırı (8.8).</summary>
    public static string StudentFooter(string studentName, string studentNumber, string studentEmail) =>
        $"\n\n—\nBu mail Öğrenci Danışmanlık Sistemi üzerinden öğrenciniz {studentName} ({studentNumber}) tarafından gönderildi. "
        + $"Yanıtınız öğrencinin okul adresine ({studentEmail}) gider.";

    /// <summary>
    /// Öğrencinin mailini doğrular: danışmanın mailiyle aynı sınırlar; alan ({ad} …) doldurulmadığı için süslü parantez
    /// serbesttir.
    /// </summary>
    public static string? ValidateStudentMessage(string? subject, string? body)
    {
        if (string.IsNullOrWhiteSpace(subject)) return "Mailin konusunu yazın.";
        if (subject.Trim().Length > SubjectMaxLength) return $"Konu en fazla {SubjectMaxLength} karakter olabilir.";
        if (subject.Contains('\n') || subject.Contains('\r')) return "Konu tek satır olmalı.";
        if (string.IsNullOrWhiteSpace(body)) return "Mailin metnini yazın.";
        return body.Trim().Length > BodyMaxLength ? $"Metin en fazla {BodyMaxLength} karakter olabilir." : null;
    }

    /// <summary>
    /// Test yönlendirmesi (8.8): yönlendirme adresi verilmişse ve alıcı OBİS kaynaklı bir adresse mail yönlendirme adresine
    /// gider, konunun başına asıl alıcı yazılır. Kişinin kendi verdiği (kişisel) ya da danışmanın bilerek yazdığı (elle)
    /// adres yönlendirilmez.
    /// </summary>
    public static EmailEnvelope ApplyTestRedirect(EmailEnvelope envelope, EmailAddressSource source, string? redirectTo)
    {
        if (source != EmailAddressSource.School || string.IsNullOrWhiteSpace(redirectTo))
        {
            return envelope;
        }
        return envelope with { To = redirectTo.Trim(), Subject = $"[Test → {envelope.To}] {envelope.Subject}" };
    }

    /// <summary>Otomatik hatırlatmanın altına eklenen bilgi satırı.</summary>
    public static string ReminderFooter(string advisorName) =>
        $"\n\n—\nBu hatırlatma Öğrenci Danışmanlık Sistemi tarafından danışmanınız {advisorName} adına otomatik gönderildi.";

    /// <summary>
    /// Alıcı adresleri: okul (OBİS), kişisel (gönderilmiş bilgi formundan) ya da ikisi. Kişisel adres yoksa okul adresine
    /// gider; iki adres aynıysa tek mail gider.
    /// </summary>
    public static IReadOnlyList<(string Address, EmailAddressSource Source)> Addresses(
        string schoolEmail, string? personalEmail, EmailAddressChoice choice)
    {
        var personal = string.IsNullOrWhiteSpace(personalEmail) ? null : personalEmail.Trim();
        if (personal is not null && string.Equals(personal, schoolEmail, StringComparison.OrdinalIgnoreCase))
        {
            personal = null;
        }
        return choice switch
        {
            EmailAddressChoice.Personal when personal is not null => [(personal, EmailAddressSource.Personal)],
            EmailAddressChoice.Both when personal is not null =>
                [(schoolEmail, EmailAddressSource.School), (personal, EmailAddressSource.Personal)],
            _ => [(schoolEmail, EmailAddressSource.School)]
        };
    }

    /// <summary>
    /// Danışmanın elle girdiği adres (8.8): öğrencinin kayıtlı adreslerinden biriyse o kaynakla (okul / kişisel), değilse
    /// "elle girilen" olarak döner. Biçim <see cref="ValidateAddress"/> ile önceden denetlenmelidir.
    /// </summary>
    public static (string Address, EmailAddressSource Source) ManualAddress(string manual, string schoolEmail, string? personalEmail)
    {
        var address = manual.Trim();
        if (string.Equals(address, schoolEmail, StringComparison.OrdinalIgnoreCase))
        {
            return (schoolEmail, EmailAddressSource.School);
        }
        if (personalEmail is not null && string.Equals(address, personalEmail.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return (personalEmail.Trim(), EmailAddressSource.Personal);
        }
        return (address, EmailAddressSource.Manual);
    }

    /// <summary>Elle girilen adresin biçimi: tek adres, boşluksuz, alan adında nokta; ilk hatanın Türkçe mesajı ya da null.</summary>
    public static string? ValidateAddress(string? address)
    {
        if (string.IsNullOrWhiteSpace(address)) return "Mail adresini yazın.";
        var text = address.Trim();
        if (text.Length > AddressMaxLength) return $"Mail adresi en fazla {AddressMaxLength} karakter olabilir.";
        var valid = !text.Any(char.IsWhiteSpace)
            && System.Net.Mail.MailAddress.TryCreate(text, out var parsed)
            && parsed.Address == text
            && parsed.DisplayName.Length == 0
            && parsed.Host.Contains('.') && !parsed.Host.StartsWith('.') && !parsed.Host.EndsWith('.');
        return valid ? null : "Geçerli bir mail adresi yazın (ör. ad@ornek.com).";
    }

    /// <summary>
    /// Son gün hatırlatması bugün gitmeli mi: kategori kapatılmamış, son güne en çok <paramref name="daysBefore"/> gün kalmış,
    /// son gün geçmemiş ve kategori bugünden önce açılmış (aynı gün açılan kategoride öğrenciler zaten bildirim aldı).
    /// </summary>
    public static bool IsReminderDue(DateOnly opensOn, DateOnly closesOn, DateTime? closedAt, DateOnly today, int daysBefore) =>
        closedAt is null
        && today <= closesOn
        && today >= closesOn.AddDays(-Math.Max(0, daysBefore))
        && opensOn < today;

    /// <summary>Başarısız denemeden sonra bekleme: 1. hatadan sonra 5 dk, 2.'den sonra 30 dk; son denemeden sonra null (Gönderilemedi).</summary>
    public static TimeSpan? RetryDelay(int attempts) =>
        attempts >= MaxAttempts ? null : attempts <= 1 ? TimeSpan.FromMinutes(5) : TimeSpan.FromMinutes(30);

    /// <summary>Hata mesajını kısaltır (kayda sunucu ayrıntısı yazılmasın diye istisna türü ve ilk satır).</summary>
    public static string ShortError(Exception ex)
    {
        var line = (ex.Message ?? "").Split('\n')[0].Trim();
        var text = $"{ex.GetType().Name}: {line}";
        return text.Length <= ErrorMaxLength ? text : text[..ErrorMaxLength];
    }

    /// <summary>Konu ve metnin baş/son boşlukları atılır, satır sonları \n'e çevrilir.</summary>
    public static string NormalizeBody(string body) => body.Replace("\r\n", "\n").Trim();
}
