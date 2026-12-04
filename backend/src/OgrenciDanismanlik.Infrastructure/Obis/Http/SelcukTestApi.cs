using System.Globalization;
using System.Text;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Infrastructure.Obis.Http;

/// <summary>
/// Okulun verdiği test servisinin (https://tf.selcuk.edu.tr/testapi) kuralları. Uygulamanın HTTP kaynağı
/// (<see cref="HttpObisDataSource"/>, <see cref="HttpObisAuthenticator"/>) ve sahte OBİS servisi (ObisMock) aynı kuralları
/// buradan kullanır; böylece ikisi aynı sözleşmeyi konuşur ve okul servisine geçmek için yalnızca adres değişir.
/// </summary>
public static class SelcukTestApi
{
    // Servisin döndürdüğü öğrenim durumları ("ogrenim_durumu")
    public const string StatusActive = "Aktif";
    public const string StatusGraduating = "Mezuniyet Aşamasında";
    public const string StatusPassive = "Pasif";
    public const string StatusFrozen = "Kayıt Dondurmuş";

    /// <summary>Servis bu adlarla gelen alanları "Unvan Ad Soyad" sırasıyla ve Türkçe alfabeye göre sıralar.</summary>
    public static readonly StringComparer TurkishComparer = StringComparer.Create(CultureInfo.GetCultureInfo("tr-TR"), ignoreCase: false);

    /// <summary>
    /// "Ad Soyad" alanını ikiye böler: son kelime soyad, öncesi ad ("Ali Can Yılmaz" → "Ali Can", "Yılmaz").
    /// Servis adı ve soyadı ayrı vermez; iki kelimeli soyadlar bu kuralla adın parçası sayılır.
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
    /// Personelin kurumsal e-postası. Servis e-posta vermez; okulun örneğindeki kural uygulanır: adın ilk harfi + soyad,
    /// Türkçe karakterler ASCII'ye çevrilerek ("Ecrin Karaca" → ekaraca@selcuk.edu.tr). Ad veya soyad yoksa boş döner.
    /// </summary>
    public static string StaffEmail(string? fullName, string domain)
    {
        var (first, last) = SplitName(fullName);
        if (first.Length == 0 || last.Length == 0)
        {
            return "";
        }
        return $"{ToAscii(first[..1])}{ToAscii(last)}@{domain}";
    }

    /// <summary>Öğrencinin kurumsal e-postası: öğrenci numarası + öğrenci alan adı (202633001@ogr.selcuk.edu.tr).</summary>
    public static string StudentEmail(string studentNumber, string domain) => $"{studentNumber.Trim()}@{domain}";

    /// <summary>
    /// Servisin öğrenim durumunu uygulamanın durumuna çevirir. Servis yalnızca dört değer verir; değişim programları,
    /// uzaklaştırma, mezuniyet ve yatay geçiş ayrıca bildirilmez. Bilinmeyen değerde null döner.
    /// </summary>
    public static StudentStatus? ParseStatus(string? text) => text?.Trim() switch
    {
        StatusActive or StatusGraduating => StudentStatus.Active,
        StatusFrozen => StudentStatus.Frozen,
        StatusPassive => StudentStatus.Withdrawn,
        _ => null
    };

    /// <summary>Uygulamanın durumunu servisin dört değerinden birine çevirir (sahte servisin veri üretimi için).</summary>
    public static string FormatStatus(StudentStatus status, bool canGraduate) => status switch
    {
        StudentStatus.Active or StudentStatus.Erasmus or StudentStatus.Farabi or StudentStatus.Mevlana
            => canGraduate ? StatusGraduating : StatusActive,
        StudentStatus.Frozen => StatusFrozen,
        _ => StatusPassive
    };

    /// <summary>Hesap aktif mi? Pasif öğrencinin hesabıyla giriş doğrulanmaz.</summary>
    public static bool IsActiveAccount(string status) => status != StatusPassive;

    /// <summary>Birim kodu: baştaki sıfır unutulmuşsa 6 haneye tamamlanır (33001 → 033001).</summary>
    public static string NormalizeUnitCode(string code)
    {
        var trimmed = code.Trim();
        return trimmed.Length < 6 && trimmed.All(char.IsAsciiDigit) ? trimmed.PadLeft(6, '0') : trimmed;
    }

    private static string ToAscii(string value)
    {
        var sb = new StringBuilder();
        foreach (var ch in value)
        {
            sb.Append(ch switch
            {
                'ç' or 'Ç' => 'c',
                'ğ' or 'Ğ' => 'g',
                'ı' or 'I' or 'İ' => 'i',
                'ö' or 'Ö' => 'o',
                'ş' or 'Ş' => 's',
                'ü' or 'Ü' => 'u',
                _ when char.IsAsciiLetterOrDigit(ch) => char.ToLowerInvariant(ch),
                _ => '\0'
            });
        }
        return sb.ToString().Replace("\0", "");
    }
}
