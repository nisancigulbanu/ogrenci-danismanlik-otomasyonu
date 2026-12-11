using System.Globalization;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Infrastructure.Obis.Http;

/// <summary>
/// Okulun öğrenci API'sinin kuralları (test servisi https://tf.selcuk.edu.tr/testapi, sürüm 2.1; canlı servis
/// https://tf.selcuk.edu.tr/api aynı uçları ve alanları sunar). Uygulamanın HTTP kaynağı (<see cref="HttpObisDataSource"/>,
/// <see cref="HttpObisAuthenticator"/>) ve sahte OBİS servisi (ObisMock) aynı kuralları buradan kullanır; böylece ikisi
/// aynı sözleşmeyi konuşur ve okul servisine geçmek için yalnızca adres değişir.
/// </summary>
public static class SelcukTestApi
{
    // Servisin döndürdüğü öğrenim durumları ("ogrenim_durumu", OBS'deki değerler). Servis belgesi listeyi "..." ile
    // bitirir; bilinen değerler aşağıdadır, bilinmeyen bir değer gelirse senkronizasyon durur (ParseStatus null döner).
    public const string StatusStudying = "OKUYOR";
    public const string StatusActivePending = "AKTİF-BEKLEMELİ";
    public const string StatusFrozen = "KAYIT DONDURMA";
    public const string StatusErasmus = "ERASMUS(GİDEN)";
    public const string StatusFarabi = "FARABİ(GİDEN)";
    public const string StatusMevlana = "MEVLANA(GİDEN)";
    public const string StatusNoRight = "ÖĞRENCİLİK HAKKI YOK";
    public const string StatusGraduated = "MEZUN";
    public const string StatusTransferredOut = "YATAY GEÇİŞ(GİDEN)";
    public const string StatusSuspended = "UZAKLAŞTIRMA";

    // Öğretim türü ("ogretim_turu")
    public const string EducationDay = "NO";
    public const string EducationEvening = "İÖ";

    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Servis "Unvan Ad Soyad" alanlarını unvana, sonra ada göre Türkçe alfabeyle sıralar.</summary>
    public static readonly StringComparer TurkishComparer = StringComparer.Create(Turkish, ignoreCase: false);

    /// <summary>Akademik unvanlar; uzun olan önce denenir ("Dr. Öğr. Üyesi", "Dr." den önce).</summary>
    private static readonly string[] Titles =
    [
        "Dr. Öğr. Üyesi", "Öğr. Gör. Dr.", "Arş. Gör. Dr.", "Prof. Dr.", "Doç. Dr.", "Öğr. Gör.", "Arş. Gör.", "Prof.", "Doç.", "Dr."
    ];

    /// <summary>
    /// "Unvan Ad Soyad" alanını üçe böler ("Dr. Öğr. Üyesi Damla Alkan" → "Dr. Öğr. Üyesi", "Damla", "Alkan").
    /// Bilinen unvan yoksa nokta ile biten baştaki kelimeler unvan sayılır. Ad ve soyad <see cref="SplitName"/> kuralıyla ayrılır.
    /// </summary>
    public static (string Title, string FirstName, string LastName) SplitTitledName(string? titledName)
    {
        var text = string.Join(' ', (titledName ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        var title = Titles.FirstOrDefault(t => text.StartsWith(t + " ", StringComparison.Ordinal));
        if (title is null)
        {
            var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var count = words.TakeWhile(w => w.EndsWith('.')).Count();
            title = string.Join(' ', words.Take(count));
        }
        var (first, last) = SplitName(text[title.Length..]);
        return (title, first, last);
    }

    /// <summary>
    /// "Ad Soyad" alanını ikiye böler: son kelime soyad, öncesi ad ("Ali Can Yılmaz" → "Ali Can", "Yılmaz").
    /// İki kelimeli soyadlar bu kuralla adın parçası sayılır (servis öğrencinin adını ve soyadını ayrı verir; bu kural yalnızca
    /// danışman ve bölüm başkanının "unvan ad soyad" alanı için kullanılır).
    /// </summary>
    public static (string FirstName, string LastName) SplitName(string? fullName)
    {
        var parts = (fullName ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return parts.Length switch
        {
            0 => ("", ""),
            1 => (parts[0], ""),
            _ => (string.Join(' ', parts[..^1]), parts[^1])
        };
    }

    /// <summary>
    /// Personelin uygulamadaki anahtarı (Advisors.StaffCode): kurumsal e-postanın "@" öncesi, küçük harfle
    /// ("EKaraca@selcuk.edu.tr" → "ekaraca"). Servis sicil vermez; danışmanı e-postasıyla tanır.
    /// </summary>
    public static string StaffKey(string email)
    {
        var trimmed = email.Trim();
        var at = trimmed.IndexOf('@');
        return (at > 0 ? trimmed[..at] : trimmed).ToLowerInvariant();
    }

    /// <summary>Öğrencinin kurumsal e-postası: öğrenci numarası + öğrenci alan adı (233301905@ogr.selcuk.edu.tr). Servis vermez.</summary>
    public static string StudentEmail(string studentNumber, string domain) => $"{studentNumber.Trim()}@{domain}";

    /// <summary>
    /// Servisin öğrenim durumunu uygulamanın durumuna çevirir. Büyük/küçük harf ve boşluk farkı önemsenmez.
    /// "AKTİF-BEKLEMELİ" (dönem kaydını henüz yaptırmamış) okuyan öğrenci sayılır. Bilinmeyen değerde null döner.
    /// </summary>
    public static StudentStatus? ParseStatus(string? text)
    {
        var value = Normalize(text);
        return value switch
        {
            StatusStudying or StatusActivePending => StudentStatus.Active,
            StatusFrozen => StudentStatus.Frozen,
            StatusNoRight => StudentStatus.Withdrawn,
            StatusGraduated => StudentStatus.Graduated,
            StatusSuspended => StudentStatus.DisciplinarySuspension,
            _ when value.StartsWith("ERASMUS", StringComparison.Ordinal) => StudentStatus.Erasmus,
            _ when value.StartsWith("FARABİ", StringComparison.Ordinal) => StudentStatus.Farabi,
            _ when value.StartsWith("MEVLANA", StringComparison.Ordinal) => StudentStatus.Mevlana,
            _ when value.StartsWith("YATAY GEÇİŞ", StringComparison.Ordinal) => StudentStatus.TransferredOut,
            _ => null
        };
    }

    /// <summary>Uygulamanın durumunu servisin değerine çevirir (sahte servisin veri üretimi için).</summary>
    public static string FormatStatus(StudentStatus status) => status switch
    {
        StudentStatus.Active => StatusStudying,
        StudentStatus.Frozen => StatusFrozen,
        StudentStatus.Graduated => StatusGraduated,
        StudentStatus.Erasmus => StatusErasmus,
        StudentStatus.Farabi => StatusFarabi,
        StudentStatus.Mevlana => StatusMevlana,
        StudentStatus.TransferredOut => StatusTransferredOut,
        StudentStatus.DisciplinarySuspension => StatusSuspended,
        _ => StatusNoRight
    };

    /// <summary>
    /// Hesap aktif mi (sahte servis için)? Öğrencilik hakkı olmayan, mezun, yatay geçişle ayrılan ve uzaklaştırma cezası
    /// süren öğrencinin hesabı doğrulanmaz.
    /// </summary>
    public static bool IsActiveAccount(StudentStatus status) =>
        status is not (StudentStatus.Withdrawn or StudentStatus.Graduated or StudentStatus.TransferredOut
            or StudentStatus.DisciplinarySuspension);

    /// <summary>Öğretim türü: "NO" normal, "İÖ" ikinci öğretim. Bilinmeyen değerde null.</summary>
    public static EducationType? ParseEducationType(string? text) => Normalize(text) switch
    {
        EducationDay => EducationType.Day,
        EducationEvening or "IO" => EducationType.Evening,
        _ => null
    };

    public static string FormatEducationType(EducationType type) => type == EducationType.Evening ? EducationEvening : EducationDay;

    /// <summary>Birim kodu: baştaki sıfır unutulmuşsa 6 haneye tamamlanır (33001 → 033001).</summary>
    public static string NormalizeUnitCode(string code)
    {
        var trimmed = code.Trim();
        return trimmed.Length < 6 && trimmed.All(char.IsAsciiDigit) ? trimmed.PadLeft(6, '0') : trimmed;
    }

    private static string Normalize(string? text) =>
        string.Join(' ', (text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToUpper(Turkish);
}
