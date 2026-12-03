using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Infrastructure.Obis.Http;
using Scalar.AspNetCore;

namespace OgrenciDanismanlik.ObisMock;

/// <summary>
/// Sahte OBİS web servisi. Okulun verdiği test servisinin (https://tf.selcuk.edu.tr/testapi) sözleşmesini birebir taklit
/// eder: aynı uçlar (/testapi altında), aynı alan adları, aynı sıralama, 404 ve 422 yanıtları. Uygulama verisini buradan
/// HTTP ile çeker (HttpObisDataSource); okul servisine geçmek için yalnızca Obis:Http:BaseUrl değişir.
/// Yalnızca okuma uçları ve hesap doğrulama vardır: OBİS'e hiçbir zaman yazılmaz.
/// Giriş noktası açık bir sınıftır (üst düzey Program değil); testler API'nin Program sınıfıyla karışmasın diye.
/// </summary>
public partial class ObisMockApp
{
    public const string ApiKeyHeader = "X-Api-Key";
    public const string BasePath = "/testapi";
    public const string Version = "1.0.0";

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
                    ["birim"] = d.Units.Count,
                    ["hesap"] = Accounts(d, configuration).Count,
                    ["ogrenci"] = d.Students.Count,
                    ["personel"] = d.Staff.Count
                },
                ApiAnahtariGerekli: !string.IsNullOrEmpty(configuration["ObisMock:ApiKey"]),
                VeriHatasi: null);
        });

        // 1 · Danışmanın öğrencileri, öğrenci numarasına göre sıralı. Sicil personelde varsa ama öğrencisi yoksa boş liste.
        api.MapGet("/danisman/{sicil}/ogrenciler", (string sicil, MockData data) =>
        {
            if (!SicilPattern().IsMatch(sicil))
            {
                return PatternMismatch("sicil", sicil, SicilPatternText);
            }
            var d = data.Current;
            var staff = d.Staff.FirstOrDefault(s => s.Sicil == sicil);
            var students = d.Students.Values.Where(s => s.AdvisorSicil == sicil)
                .OrderBy(s => s.Student.StudentNumber, StringComparer.Ordinal)
                .Select(s => ToOgrenci(d, s))
                .ToList();
            if (staff is null && students.Count == 0)
            {
                return Results.NotFound(new HataResponse($"{sicil} sicil numaralı danışman bulunamadı."));
            }
            return Results.Ok(new DanismanOgrencileriResponse(sicil, staff?.UnvanAdSoyad, students.Count, students));
        });

        // Tek öğrencinin bilgileri ve danışmanı
        api.MapGet("/ogrenci/{ogrenci_no}", (string ogrenci_no, MockData data) =>
        {
            if (!StudentNumberPattern().IsMatch(ogrenci_no))
            {
                return PatternMismatch("ogrenci_no", ogrenci_no, StudentNumberPatternText);
            }
            var d = data.Current;
            if (!d.Students.TryGetValue(ogrenci_no, out var s))
            {
                return Results.NotFound(new HataResponse($"{ogrenci_no} numaralı öğrenci bulunamadı."));
            }
            var o = ToOgrenci(d, s);
            var advisor = d.Staff.FirstOrDefault(x => x.Sicil == s.AdvisorSicil);
            return Results.Ok(new OgrenciDetayResponse(o.OgrenciNo, o.AdSoyad, o.Fakulte, o.Bolum, o.Sinif, o.Gano,
                o.MezunOlabilir, o.OgrenimDurumu, o.Uyruk, s.AdvisorSicil, advisor?.UnvanAdSoyad));
        });

        // 2 · Birimin personeli: unvana, sonra ada göre (Türkçe alfabe). Baştaki sıfır unutulursa 6 haneye tamamlanır.
        api.MapGet("/birim/{birimkod}/personel", (string birimkod, MockData data) =>
        {
            if (!SicilPattern().IsMatch(birimkod))
            {
                return PatternMismatch("birimkod", birimkod, SicilPatternText);
            }
            var d = data.Current;
            var code = SelcukTestApi.NormalizeUnitCode(birimkod);
            if (d.Units.FirstOrDefault(u => u.Code == code) is not { } unit)
            {
                return Results.NotFound(new HataResponse($"{code} kodlu birim bulunamadı."));
            }
            var staff = d.Staff.Where(s => s.UnitCode == unit.Code)
                .OrderBy(s => s.Unvan, SelcukTestApi.TurkishComparer).ThenBy(s => s.AdSoyad, SelcukTestApi.TurkishComparer)
                .Select(s => new PersonelResponse(s.Sicil, s.Unvan, s.AdSoyad, s.UnvanAdSoyad))
                .ToList();
            return Results.Ok(new BirimPersoneliResponse(unit.Code, unit.Name, unit.Faculty, staff.Count, staff));
        });

        // Tüm birimler ve personel sayıları
        api.MapGet("/birimler", (MockData data) =>
        {
            var d = data.Current;
            return d.Units.OrderBy(u => u.Code, StringComparer.Ordinal)
                .Select(u => new BirimOzetiResponse(u.Code, u.Name, u.Faculty, d.Staff.Count(s => s.UnitCode == u.Code)));
        });

        // 3 · Hesap doğrulama: e-posta + şifre → yalnızca doğru/yanlış (HTTP her iki durumda 200). Hesabın var olup olmadığı
        // ayrıca belirtilmez. Şifre hiçbir yere yazılmaz ve loglanmaz. Personel ve öğrenci şifreleri ayrı ayarlanır;
        // pasif öğrencinin hesabı doğrulanmaz. Danışman ve öğrenci dışındaki personel (ör. sistem yöneticisi)
        // "ObisMock:ExtraStaffEmails" ile tanıtılır.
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
        foreach (var s in d.Students.Values)
        {
            if (SelcukTestApi.IsActiveAccount(SelcukTestApi.FormatStatus(s.Student.Status, s.Student.CanGraduate)))
            {
                accounts.TryAdd(SelcukTestApi.StudentEmail(s.Student.StudentNumber, TestApiData.StudentDomain), studentPassword);
            }
        }
        return accounts;
    }

    private static OgrenciResponse ToOgrenci(TestApiData d, MockStudent s)
    {
        var x = s.Student;
        var unit = d.Units.FirstOrDefault(u => u.Code == x.DepartmentCode);
        return new OgrenciResponse(
            x.StudentNumber, $"{x.FirstName} {x.LastName}", unit?.Faculty ?? "", unit?.Name ?? "", x.ClassYear,
            // Dönemi tamamlanmamış 1. sınıflarda servis 0.00 verir
            x.Gpa ?? 0.00m, x.CanGraduate, SelcukTestApi.FormatStatus(x.Status, x.CanGraduate), "T.C.");
    }

    private const string SicilPatternText = @"^\d{1,10}$";
    private const string StudentNumberPatternText = @"^\d{5,12}$";

    [GeneratedRegex(SicilPatternText)]
    private static partial Regex SicilPattern();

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
                    msg = $"String should match pattern '{pattern}'", input, ctx = new { pattern }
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
