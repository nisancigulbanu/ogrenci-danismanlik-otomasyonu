using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Domain.Enums;
using OgrenciDanismanlik.Infrastructure.Obis.Http;
using Scalar.AspNetCore;

namespace OgrenciDanismanlik.ObisMock;

/// <summary>
/// Sahte OBİS web servisi. Okulun öğrenci API'sinin (sürüm 2.1, https://tf.selcuk.edu.tr/testapi) sözleşmesini birebir
/// taklit eder: aynı uçlar (/testapi altında), aynı alan adları, aynı sıralama, 404 ve 422 yanıtları. Uygulama verisini
/// buradan HTTP ile çeker (HttpObisDataSource); okul servisine geçmek için yalnızca adres değişir.
/// Yalnızca okuma uçları ve hesap doğrulama vardır: OBİS'e hiçbir zaman yazılmaz.
/// Giriş noktası açık bir sınıftır (üst düzey Program değil); testler API'nin Program sınıfıyla karışmasın diye.
/// </summary>
public partial class ObisMockApp
{
    public const string ApiKeyHeader = "X-Api-Key";
    public const string BasePath = "/testapi";
    public const string Version = "2.1.0";

    public static void Main(string[] args) => Build(WebApplication.CreateBuilder(args)).Run();

    public static WebApplication Build(WebApplicationBuilder builder)
    {
        builder.Services.ConfigureHttpJsonOptions(o =>
        {
            o.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower;
            o.SerializerOptions.Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping;   // Türkçe karakterler olduğu gibi
        });
        builder.Services.AddOpenApi();
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<IAppClock>(sp => AppClock.Turkey(sp.GetRequiredService<TimeProvider>()));
        builder.Services.AddSingleton<MockData>();

        var app = builder.Build();
        app.MapOpenApi();
        app.MapScalarApiReference();

        // Servis anahtarı tanımlıysa her istekte "X-Api-Key" başlığı zorunludur (okul servisi de isteğe bağlı anahtar destekler)
        var apiKey = app.Configuration["ObisMock:ApiKey"];
        if (!string.IsNullOrEmpty(apiKey))
        {
            app.Use(async (context, next) =>
            {
                if (context.Request.Path.StartsWithSegments(BasePath) &&
                    !context.Request.Path.StartsWithSegments(BasePath + "/health") &&
                    !FixedTimeEquals(context.Request.Headers[ApiKeyHeader].ToString(), apiKey))
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    await context.Response.WriteAsJsonAsync(new HataResponse("Geçersiz veya eksik API anahtarı."));
                    return;
                }
                await next();
            });
        }

        MapEndpoints(app);
        return app;
    }

    private static void MapEndpoints(WebApplication app)
    {
        var api = app.MapGroup(BasePath);

        // Servis durumu ve kayıt sayıları
        api.MapGet("/health", (MockData data, IConfiguration configuration) =>
        {
            var d = data.Current;
            return new SaglikResponse("calisiyor", Version, d.LoadedAt,
                new Dictionary<string, int>
                {
                    ["bolum"] = d.Units.Count,
                    ["danisman"] = d.Staff.Count,
                    ["hesap"] = Accounts(d, configuration).Count,
                    ["ogrenci"] = d.Students.Count
                },
                ApiAnahtariGerekli: !string.IsNullOrEmpty(configuration["ObisMock:ApiKey"]),
                VeriHatasi: null);
        });

        // 1 · Danışmanın bilgileri ve öğrencileri, öğrenci numarasına göre sıralı. E-posta büyük/küçük harf duyarsız.
        //     Danışman kayıtlıysa ama öğrencisi yoksa boş liste.
        api.MapGet("/danisman/{eposta}", (string eposta, MockData data) =>
        {
            if (eposta.Length is < 3 or > 254)
            {
                return LengthMismatch("eposta", eposta);
            }
            var d = data.Current;
            var staff = d.Staff.FirstOrDefault(s => string.Equals(s.Email, eposta.Trim(), StringComparison.OrdinalIgnoreCase));
            if (staff is null)
            {
                return Results.NotFound(new HataResponse("Bu e-posta adresiyle eşleştirilmiş danışman bulunamadı."));
            }
            var students = d.Students.Values.Where(s => s.AdvisorEmail == staff.Email)
                .OrderBy(s => s.Student.StudentNumber, StringComparer.Ordinal)
                .Select(s => ToOgrenci(d, s))
                .ToList();
            return Results.Ok(new DanismanOgrencileriResponse(staff.UnvanAdSoyad, staff.Email, students.Count, students));
        });

        // 2 · Bölümün danışmanları: danışmanlık öğrencisi olanlar, unvana sonra ada göre (Türkçe alfabe).
        //     Baştaki sıfır unutulursa 6 haneye tamamlanır.
        api.MapGet("/birim/{birimkod}/danismanlar", (string birimkod, MockData data) =>
        {
            if (!UnitCodePattern().IsMatch(birimkod))
            {
                return PatternMismatch("birimkod", birimkod, UnitCodePatternText);
            }
            var d = data.Current;
            var code = SelcukTestApi.NormalizeUnitCode(birimkod);
            if (d.Units.FirstOrDefault(u => u.Code == code) is not { } unit)
            {
                return Results.NotFound(new HataResponse($"{code} kodlu birim tanımlı değil."));
            }
            var advisors = d.Staff
                .Select(s => (Staff: s, Count: d.Students.Values.Count(x => x.AdvisorEmail == s.Email && x.Student.DepartmentCode == unit.Code
                                                                              && SelcukTestApi.IsActiveAccount(x.Student.Status))))
                .Where(x => x.Staff.UnitCode == unit.Code && d.Students.Values.Any(s => s.AdvisorEmail == x.Staff.Email))
                .OrderBy(x => x.Staff.Unvan, SelcukTestApi.TurkishComparer)
                .ThenBy(x => $"{x.Staff.Ad} {x.Staff.Soyad}", SelcukTestApi.TurkishComparer)
                .Select(x => new BirimDanismaniResponse(x.Staff.UnvanAdSoyad, x.Staff.Email, x.Count))
                .ToList();
            return Results.Ok(new BirimDanismanlariResponse(unit.Code, unit.Name, unit.Faculty, advisors.Count, advisors));
        });

        // 3 · Öğrencinin bilgileri ve danışmanı
        api.MapGet("/ogrenci/{ogrenci_no}", (string ogrenci_no, MockData data) =>
        {
            if (!StudentNumberPattern().IsMatch(ogrenci_no))
            {
                return PatternMismatch("ogrenci_no", ogrenci_no, StudentNumberPatternText);
            }
            var d = data.Current;
            if (!d.Students.TryGetValue(ogrenci_no, out var s))
            {
                return Results.NotFound(new HataResponse("Öğrenci bulunamadı."));
            }
            var o = ToOgrenci(d, s);
            var advisor = d.Staff.FirstOrDefault(x => x.Email == s.AdvisorEmail);
            return Results.Ok(new OgrenciDetayResponse(o.OgrenciNo, o.Ad, o.Soyad, o.Cinsiyet, o.Fakulte, o.Birimkod, o.Bolum,
                o.OgretimTuru, o.OkulTuru, o.Sinif, o.Gano, o.Akts, o.OgrenimDurumu, o.Uyruk,
                advisor?.UnvanAdSoyad, advisor?.Email));
        });

        // 4 · Bölüm ayarları (birim kodu, bölüm başkanı) ve son güncelleme zamanları
        api.MapGet("/ayarlar", (MockData data) =>
        {
            var d = data.Current;
            var updated = d.LoadedAt.ToOffset(TimeSpan.FromHours(3)).ToString("yyyy-MM-dd'T'HH:mm:sszzz");
            var units = d.Units.OrderBy(u => u.Code, StringComparer.Ordinal)
                .Select(u =>
                {
                    var head = u.HeadEmail is null ? null : d.Staff.FirstOrDefault(s => s.Email == u.HeadEmail);
                    return new BolumAyariResponse(u.Code, u.Name, u.Faculty, head?.UnvanAdSoyad, head?.Email, updated);
                })
                .ToList();
            return new AyarlarResponse(updated, units);
        });

        // 5 · Hesap doğrulama (yalnızca test servisinde vardır): e-posta + şifre → yalnızca doğru/yanlış (HTTP her iki
        // durumda 200). Hesabın var olup olmadığı ayrıca belirtilmez. Şifre hiçbir yere yazılmaz ve loglanmaz. Personel ve
        // öğrenci şifreleri ayrı ayarlanır; öğrencilik hakkı olmayan öğrencinin hesabı doğrulanmaz. Danışman ve öğrenci
        // dışındaki personel (ör. sistem yöneticisi) "ObisMock:ExtraStaffEmails" ile tanıtılır.
        api.MapPost("/hesap/dogrula", (HesapDogrulamaIstegi? request, MockData data, IConfiguration configuration) =>
        {
            if (request?.Eposta is null || request.Sifre is null)
            {
                return MissingBodyField(request?.Eposta is null ? "eposta" : "sifre");
            }
            var email = request.Eposta.Trim();
            var known = Accounts(data.Current, configuration).TryGetValue(email, out var password) && !string.IsNullOrEmpty(password);
            // Bilinmeyen e-postada da karşılaştırma yapılır: yanıt süresinden hesabın varlığı anlaşılmasın
            var valid = FixedTimeEquals(request.Sifre, password ?? "") && known;
            return Results.Ok(new HesapDogrulamaYaniti(email, valid));
        });
    }

    /// <summary>Aktif hesaplar: e-posta → şifre (e-posta büyük/küçük harf duyarsız).</summary>
    private static Dictionary<string, string?> Accounts(TestApiData d, IConfiguration configuration)
    {
        var staffPassword = configuration["ObisMock:PersonnelPassword"];
        var studentPassword = configuration["ObisMock:StudentPassword"];
        var accounts = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var email in d.Staff.Select(s => s.Email)
                     .Concat(configuration.GetSection("ObisMock:ExtraStaffEmails").Get<string[]>() ?? [])
                     .Where(e => !string.IsNullOrWhiteSpace(e)))
        {
            accounts.TryAdd(email.Trim(), staffPassword);
        }
        foreach (var s in d.Students.Values.Where(s => SelcukTestApi.IsActiveAccount(s.Student.Status)))
        {
            accounts.TryAdd(SelcukTestApi.StudentEmail(s.Student.StudentNumber, TestApiData.StudentDomain), studentPassword);
        }
        return accounts;
    }

    private static OgrenciResponse ToOgrenci(TestApiData d, MockStudent s)
    {
        var x = s.Student;
        var unit = d.Units.FirstOrDefault(u => u.Code == x.DepartmentCode);
        // Sahte kaynakta cinsiyet ve okul türü yok: numaradan sabit bir değer seçilir (uygulama bu alanları kullanmaz)
        var lastDigit = x.StudentNumber[^1] - '0';
        return new OgrenciResponse(
            x.StudentNumber, x.FirstName, x.LastName, lastDigit % 2 == 0 ? "K" : "E", unit?.Faculty ?? "", unit?.Code, unit?.Name ?? "",
            SelcukTestApi.FormatEducationType(x.EducationType), lastDigit == 7 ? "MTOK" : "GOK", x.ClassYear,
            // Dönemi tamamlanmamış 1. sınıflarda servis 0.00 verir
            x.Gpa ?? 0.00m, x.TotalEcts, SelcukTestApi.FormatStatus(x.Status), "TÜRKİYE CUMHURİYETİ");
    }

    private const string UnitCodePatternText = @"^\d{1,10}$";
    private const string StudentNumberPatternText = @"^\d{5,15}$";

    [GeneratedRegex(UnitCodePatternText)]
    private static partial Regex UnitCodePattern();

    [GeneratedRegex(StudentNumberPatternText)]
    private static partial Regex StudentNumberPattern();

    /// <summary>FastAPI'nin doğrulama hatası (422) biçimi.</summary>
    private static IResult PatternMismatch(string name, string input, string pattern) =>
        Results.Json(new
        {
            detail = new[]
            {
                new
                {
                    type = "string_pattern_mismatch", loc = new[] { "path", name },
                    msg = $"String should match pattern '{pattern}'", input, ctx = (object)new { pattern }
                }
            }
        }, statusCode: StatusCodes.Status422UnprocessableEntity);

    private static IResult LengthMismatch(string name, string input) =>
        Results.Json(new
        {
            detail = new[]
            {
                new
                {
                    type = input.Length < 3 ? "string_too_short" : "string_too_long", loc = new[] { "path", name },
                    msg = input.Length < 3 ? "String should have at least 3 characters" : "String should have at most 254 characters",
                    input
                }
            }
        }, statusCode: StatusCodes.Status422UnprocessableEntity);

    private static IResult MissingBodyField(string name) =>
        Results.Json(new
        {
            detail = new[] { new { type = "missing", loc = new[] { "body", name }, msg = "Field required" } }
        }, statusCode: StatusCodes.Status422UnprocessableEntity);

    /// <summary>Sabit süreli karşılaştırma: yanıt süresinden şifrenin/anahtarın ne kadarının doğru olduğu anlaşılamaz.</summary>
    private static bool FixedTimeEquals(string given, string expected) =>
        CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(Encoding.UTF8.GetBytes(given)), SHA256.HashData(Encoding.UTF8.GetBytes(expected)));
}
