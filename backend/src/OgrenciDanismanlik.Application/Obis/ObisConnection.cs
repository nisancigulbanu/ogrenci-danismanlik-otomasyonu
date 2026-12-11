using System.Text.RegularExpressions;

namespace OgrenciDanismanlik.Application.Obis;

// OBİS bağlantı ayarları (9.2): panelden değiştirilen adres, anahtar, birim kodları, bekleme ve zaman aşımı.

/// <summary>Panelde gösterilen ayarlar. API anahtarının kendisi hiçbir zaman dönmez; yalnızca tanımlı olup olmadığı.</summary>
public sealed record ObisConnectionDto(
    string BaseUrl,
    bool HasApiKey,
    IReadOnlyList<string> DepartmentCodes,
    int RequestDelayMilliseconds,
    int TimeoutSeconds,
    // "Panel": veritabanındaki ayar; "File": ayar dosyası (panelden henüz kaydedilmedi).
    string Origin,
    DateTime? UpdatedAt,
    string? UpdatedByName,
    // Adreste kullanılabilecek sunucular (ayar dosyası, Obis:AllowedHosts).
    IReadOnlyList<string> AllowedHosts,
    // Uygulamanın veri kaynağı: "Http" (OBİS servisi) ya da "Fake" (uygulama içi sahte veri; panel ayarı kullanılmaz).
    string DataSource,
    // Geliştirmede giriş ekranındaki kaynak seçimi açıksa seçili kaynağın adı (ör. "Okul test API").
    string? DevSourceLabel);

/// <summary>
/// Kaydetme isteği. ApiKey: null → değişmez, "" → silinir, değer → yenisi. RemoveApiKey ayrıca açıkça silmek içindir.
/// </summary>
public sealed record ObisConnectionRequest(
    string BaseUrl, string? ApiKey, bool RemoveApiKey, IReadOnlyList<string> DepartmentCodes,
    int RequestDelayMilliseconds, int TimeoutSeconds);

/// <summary>"Bağlantıyı sına" isteği: kaydetmeden önce formdaki adres denenebilir. ApiKey boşsa kayıtlı anahtar kullanılır.</summary>
public sealed record ObisConnectionTestRequest(string BaseUrl, string? ApiKey, int TimeoutSeconds);

/// <summary>Sınama sonucu: servisin "health" ucuna tek istek. Kayıt sayıları kişi bilgisi içermez.</summary>
public sealed record ObisConnectionTestResult(
    bool Succeeded, string Message, string? ServiceVersion, IReadOnlyDictionary<string, int>? Counts, long ElapsedMilliseconds);

/// <summary>Bağlantıda kullanılan değerler (kaynağı ne olursa olsun).</summary>
public sealed record ObisConnectionValues(
    string BaseUrl, IReadOnlyList<string> DepartmentCodes, int RequestDelayMilliseconds, int TimeoutSeconds, bool HasApiKey);

/// <summary>Ayar dosyası ve ortamdan gelen, panelden değişmeyen bilgiler (Infrastructure doldurur).</summary>
public interface IObisConnectionEnvironment
{
    IReadOnlyList<string> AllowedHosts { get; }

    /// <summary>Panelde kayıt yokken geçerli olan değerler (ayar dosyası ya da geliştirmede seçili kaynak).</summary>
    ObisConnectionValues FileDefaults { get; }

    string DataSource { get; }

    string? DevSourceLabel { get; }

    // Panelde kayıt yokken geçerli olan API anahtarı (ayar dosyası). Yalnızca sınamada kullanılır.
    string? FileApiKey { get; }
}

/// <summary>Gizli değerleri (API anahtarı) veritabanına yazmadan önce şifreler.</summary>
public interface ISecretProtector
{
    string Protect(string plainText);

    // Çözülemezse (anahtar halkası değişmiş) null.
    string? Unprotect(string protectedText);
}

/// <summary>Servisin "health" ucuna tek istek atarak bağlantıyı sınar.</summary>
public interface IObisConnectionTester
{
    Task<ObisConnectionTestResult> TestAsync(Uri baseUri, string? apiKey, int timeoutSeconds, CancellationToken cancellationToken = default);
}

/// <summary>Ayar doğrulama kuralları (saf, birim testli).</summary>
public static partial class ObisConnectionRules
{
    public const int MaxDepartmentCodes = 20;
    public const int MaxRequestDelayMilliseconds = 5000;
    public const int MinTimeoutSeconds = 5;
    public const int MaxTimeoutSeconds = 120;
    public const int MaxBaseUrlLength = 300;
    public const int MaxApiKeyLength = 200;

    private static readonly string[] LoopbackHosts = ["localhost", "127.0.0.1", "[::1]", "::1"];

    /// <summary>
    /// Adres kuralı: tam adres, https (yalnızca bu makinedeki geliştirme servisi için http), kullanıcı adı/şifre, sorgu ve
    /// parça içermez, sunucusu izinli listededir. Giriş şifreleri bu adrese gittiği için liste kodda değil ayar dosyasındadır.
    /// Geçerliyse null, değilse Türkçe mesaj.
    /// </summary>
    public static string? ValidateBaseUrl(string? baseUrl, IReadOnlyCollection<string> allowedHosts)
    {
        var text = baseUrl?.Trim() ?? "";
        if (text.Length == 0)
        {
            return "Servis adresi zorunludur.";
        }
        if (text.Length > MaxBaseUrlLength)
        {
            return $"Servis adresi en fazla {MaxBaseUrlLength} karakter olabilir.";
        }
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            return "Servis adresi http(s):// ile başlayan tam bir adres olmalıdır.";
        }
        var loopback = LoopbackHosts.Contains(uri.Host, StringComparer.OrdinalIgnoreCase);
        if (uri.Scheme == Uri.UriSchemeHttp && !loopback)
        {
            return "Servis adresi https olmalıdır (şifreler bu adrese gönderilir).";
        }
        if (!string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment))
        {
            return "Servis adresi kullanıcı adı, şifre, sorgu (?) ya da # içeremez.";
        }
        if (allowedHosts.Count == 0)
        {
            return "İzinli sunucu listesi boş (ayar dosyasında Obis:AllowedHosts); sistem yöneticisine başvurun.";
        }
        if (!allowedHosts.Any(h => string.Equals(h.Trim(), uri.Host, StringComparison.OrdinalIgnoreCase)))
        {
            return $"{uri.Host} izinli sunucular arasında değil. İzinli: {string.Join(", ", allowedHosts)}.";
        }
        return null;
    }

    /// <summary>Birim kodlarını temizler: boşlar atılır, baştaki sıfır tamamlanır (33001 → 033001), tekrarlar atılır.</summary>
    public static IReadOnlyList<string> NormalizeDepartmentCodes(IEnumerable<string>? codes) =>
        (codes ?? []).Select(c => c?.Trim() ?? "").Where(c => c.Length > 0)
            .Select(c => c.Length < 6 && c.All(char.IsAsciiDigit) ? c.PadLeft(6, '0') : c)
            .Distinct(StringComparer.Ordinal).ToList();

    /// <summary>Tüm alanları doğrular; hata yoksa boş sözlük (JSON alan adı → mesaj).</summary>
    public static Dictionary<string, string> Validate(ObisConnectionRequest request, IReadOnlyCollection<string> allowedHosts)
    {
        var errors = new Dictionary<string, string>();
        if (ValidateBaseUrl(request.BaseUrl, allowedHosts) is { } urlError)
        {
            errors["baseUrl"] = urlError;
        }
        if (request.ApiKey is { Length: > MaxApiKeyLength })
        {
            errors["apiKey"] = $"API anahtarı en fazla {MaxApiKeyLength} karakter olabilir.";
        }
        var codes = NormalizeDepartmentCodes(request.DepartmentCodes);
        if (codes.Count == 0)
        {
            errors["departmentCodes"] = "En az bir birim kodu girin (ör. 033001).";
        }
        else if (codes.Count > MaxDepartmentCodes)
        {
            errors["departmentCodes"] = $"En fazla {MaxDepartmentCodes} birim kodu girilebilir.";
        }
        else if (codes.FirstOrDefault(c => !UnitCode().IsMatch(c)) is { } bad)
        {
            errors["departmentCodes"] = $"Birim kodu 6 haneli bir sayı olmalıdır: {bad}.";
        }
        if (request.RequestDelayMilliseconds is < 0 or > MaxRequestDelayMilliseconds)
        {
            errors["requestDelayMilliseconds"] = $"İstekler arası bekleme 0–{MaxRequestDelayMilliseconds} ms olmalıdır.";
        }
        if (request.TimeoutSeconds is < MinTimeoutSeconds or > MaxTimeoutSeconds)
        {
            errors["timeoutSeconds"] = $"Zaman aşımı {MinTimeoutSeconds}–{MaxTimeoutSeconds} saniye olmalıdır.";
        }
        return errors;
    }

    /// <summary>Adres sonda "/" ile (göreli uç yolları adrese eklensin diye).</summary>
    public static Uri ToBaseUri(string baseUrl) => new(baseUrl.Trim().TrimEnd('/') + "/");

    [GeneratedRegex("^[0-9]{6}$")]
    private static partial Regex UnitCode();
}
