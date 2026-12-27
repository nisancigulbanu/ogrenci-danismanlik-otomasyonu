using System.Net;
using System.Text;
using System.Text.Json.Nodes;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>
/// Okulun öğrenci API'sinin (sürüm 2.1) örnek cevapları. Testler okula istek göndermez: istemcinin çağırdığı adreslere
/// buradaki JSON döner. Alan adları servisin belgesindekilerdir; kişiler kurgusaldır.
/// </summary>
internal sealed class SchoolApiStub : HttpMessageHandler
{
    public const string Department = "033001";
    public const string HeadEmail = "oekinci@selcuk.edu.tr";
    public const string AdvisorEmail = "ekaraca@selcuk.edu.tr";
    public const string StudentNumber = "233301905";
    public const string Password = "Ornek-Sifre-1";

    /// <summary>Gönderilen istekler ("GET birim/033001/danismanlar").</summary>
    public List<string> Requests { get; } = [];

    /// <summary>Doluysa istekte bu servis anahtarı aranır (canlı servis isteyebilir).</summary>
    public string? RequiredApiKey { get; init; }

    public HttpClient Client() => new(this) { BaseAddress = new Uri("http://obis.test/testapi/") };

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = Uri.UnescapeDataString(request.RequestUri!.AbsolutePath)["/testapi/".Length..];
        Requests.Add($"{request.Method} {path}");
        if (RequiredApiKey is not null
            && !(request.Headers.TryGetValues("X-API-Key", out var keys) && keys.Contains(RequiredApiKey)))
        {
            return Json(HttpStatusCode.Unauthorized, """{ "detail": "Geçersiz API anahtarı." }""");
        }
        if (path == "hesap/dogrula")
        {
            var body = JsonNode.Parse(await request.Content!.ReadAsStringAsync(cancellationToken))!;
            var valid = (string?)body["eposta"] == AdvisorEmail && (string?)body["sifre"] == Password;
            return Json(HttpStatusCode.OK, new JsonObject { ["eposta"] = (string?)body["eposta"], ["dogrulandi"] = valid }.ToJsonString());
        }
        return Responses.TryGetValue(path, out var json)
            ? Json(HttpStatusCode.OK, json)
            : Json(HttpStatusCode.NotFound, """{ "detail": "Bulunamadı." }""");
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string json) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private static string Student(string no, string name, string surname, int classYear, string gpa, string ects, string status, string education = "NO") =>
        $$"""
        { "ogrenci_no": "{{no}}", "ad": "{{name}}", "soyad": "{{surname}}", "cinsiyet": "K", "birimkod": "033001",
          "ogretim_turu": "{{education}}", "okul_turu": "GOK", "sinif": {{classYear}}, "gano": {{gpa}}, "akts": {{ects}},
          "ogrenim_durumu": "{{status}}", "uyruk": "TÜRKİYE CUMHURİYETİ" }
        """;

    private static readonly Dictionary<string, string> Responses = new()
    {
        ["ayarlar"] = """
            { "son_guncelleme": "2026-12-20T02:00:00", "bolumler": [ { "birimkod": "033001", "bolum": "Bilgisayar Mühendisliği",
              "fakulte": "Teknoloji Fakültesi", "bolum_baskani": "Prof. Dr. Onur Ekinci", "bolum_baskani_eposta": "oekinci@selcuk.edu.tr" } ] }
            """,
        ["birim/033001/danismanlar"] = """
            { "birimkod": "033001", "bolum": "Bilgisayar Mühendisliği", "fakulte": "Teknoloji Fakültesi", "danisman_sayisi": 2,
              "danismanlar": [
                { "unvan_ad_soyad": "Doç. Dr. Ecrin Karaca", "eposta": "EKaraca@selcuk.edu.tr", "ogrenci_sayisi": 5 },
                { "unvan_ad_soyad": "Prof. Dr. Onur Ekinci", "eposta": "oekinci@selcuk.edu.tr", "ogrenci_sayisi": 7 } ] }
            """,
        ["danisman/EKaraca@selcuk.edu.tr"] = $$"""
            { "unvan_ad_soyad": "Doç. Dr. Ecrin Karaca", "eposta": "ekaraca@selcuk.edu.tr", "ogrenci_sayisi": 5, "ogrenciler": [
              {{Student("213301901", "Kaan", "Tunç", 4, "3.87", "232", "OKUYOR")}},
              {{Student(StudentNumber, "Elif", "Yıldırım", 4, "3.12", "198.5", "OKUYOR")}},
              {{Student("243301902", "Osman", "Yalçın", 3, "2.75", "130", "OKUYOR", "İÖ")}},
              {{Student("253301903", "Ayşe", "Kılıç", 2, "3.48", "70", "AKTİF-BEKLEMELİ")}},
              {{Student("263301904", "Doğukan", "Erdem", 1, "0.00", "0", "OKUYOR")}} ] }
            """,
        ["danisman/oekinci@selcuk.edu.tr"] = $$"""
            { "unvan_ad_soyad": "Prof. Dr. Onur Ekinci", "eposta": "oekinci@selcuk.edu.tr", "ogrenci_sayisi": 7, "ogrenciler": [
              {{Student("223301911", "Merve", "Aydın", 4, "1.64", "150", "OKUYOR")}},
              {{Student("233301912", "Emre", "Şahin", 4, "2.90", "190", "OKUYOR")}},
              {{Student("243301913", "Selin", "Koç", 3, "3.20", "128", "ERASMUS(GİDEN)")}},
              {{Student("243301914", "Burak", "Arslan", 3, "2.41", "120", "OKUYOR")}},
              {{Student("253301915", "Zehra", "Polat", 2, "1.90", "62", "KAYIT DONDURMA")}},
              {{Student("263301916", "Mert", "Yavuz", 1, "0.00", "0", "OKUYOR")}},
              {{Student("223301917", "Ali", "Doğan", 3, "1.20", "90", "ÖĞRENCİLİK HAKKI YOK")}} ] }
            """
    };
}
