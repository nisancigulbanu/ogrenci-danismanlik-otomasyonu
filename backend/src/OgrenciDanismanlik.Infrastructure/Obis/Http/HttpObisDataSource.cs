using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Obis;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Infrastructure.Obis.Http;

/// <summary>
/// OBİS verisini okulun test servisinin sözleşmesiyle (https://tf.selcuk.edu.tr/testapi, <see cref="SelcukTestApi"/>) okur.
/// Geliştirmede aynı sözleşmeyi sunan sahte OBİS servisine (ObisMock) bağlanır. Yalnızca GET istekleri atar; OBİS'e
/// hiçbir zaman yazmaz. Sistemde tanımlı her birim kodu için: birimin personeli → her personelin danışmanı olduğu
/// öğrenciler. İstekler sırayla ve aralarında bekleme bırakılarak gönderilir (servisi boğmamak için).
/// Herhangi bir istek başarısız olursa senkronizasyon hiç başlamaz (eksik veriyle öğrenciler pasife alınmasın).
///
/// Servisin vermediği bilgiler (plan: docs/planlar/7.1-okul-test-api.md):
/// e-posta (kuraldan türetilir), bölüm başkanı, kayıt tarihi (sınıftan tahmin edilir), AKTS, öğretim türü, disiplin cezası,
/// normal süreyi aşma, dönemler ve dönem sonuçları, danışmanlığın başlangıç tarihi (ilk görüldüğü gün sayılır).
/// </summary>
public sealed class HttpObisDataSource(
    HttpClient http, IOptionsMonitor<ObisOptions> options, IAppClock clock, IObisSourceSelector? selector = null) : IObisDataSource
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    private const string DefaultStaffDomain = "selcuk.edu.tr";
    private const string DefaultStudentDomain = "ogr.selcuk.edu.tr";

    public async Task<ObisSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default)
    {
        var settings = options.CurrentValue;
        // Geliştirmede seçili kaynağın (Obis:SourceSwitch) birim kodları ve bekleme süresi önceliklidir
        var selected = selector?.Current;
        var configuredCodes = selected is { DepartmentCodes.Count: > 0 } ? selected.DepartmentCodes : settings.DepartmentCodes;
        var codes = configuredCodes.Where(c => !string.IsNullOrWhiteSpace(c))
            .Select(SelcukTestApi.NormalizeUnitCode).Distinct().ToList();
        if (codes.Count == 0)
        {
            throw new InvalidOperationException("Sistemde tanımlı bölüm kodu yok (Obis:DepartmentCodes).");
        }

        var staffDomain = string.IsNullOrWhiteSpace(settings.StaffEmailDomain) ? DefaultStaffDomain : settings.StaffEmailDomain.Trim();
        var studentDomain = string.IsNullOrWhiteSpace(settings.StudentEmailDomain) ? DefaultStudentDomain : settings.StudentEmailDomain.Trim();
        var delay = TimeSpan.FromMilliseconds(Math.Max(0, selected?.RequestDelayMilliseconds ?? settings.Http.RequestDelayMilliseconds));
        var heads = (selected is { DepartmentHeads.Count: > 0 } ? selected.DepartmentHeads : settings.DepartmentHeads)
            .ToDictionary(h => SelcukTestApi.NormalizeUnitCode(h.Key), h => h.Value);
        var baseUri = selector?.BaseUri;
        var today = clock.Today;

        var departments = new List<ObisDepartment>();
        var advisors = new Dictionary<string, ObisAdvisor>(StringComparer.Ordinal);
        var students = new Dictionary<string, ObisStudent>(StringComparer.Ordinal);
        var assignments = new Dictionary<string, ObisAdvisorAssignment>(StringComparer.Ordinal);
        var firstRequest = true;

        async Task<T?> Get<T>(string path, string what) where T : class
        {
            if (!firstRequest && delay > TimeSpan.Zero)
            {
                await Task.Delay(delay, cancellationToken);
            }
            firstRequest = false;
            return await GetAsync<T>(baseUri is null ? new Uri(path, UriKind.Relative) : new Uri(baseUri, path), what, cancellationToken);
        }

        foreach (var code in codes)
        {
            var unit = await Get<UnitStaffDto>($"birim/{Uri.EscapeDataString(code)}/personel", "birim personeli")
                ?? throw new InvalidOperationException($"Bölüm kodu OBİS'te bulunamadı: {code}.");
            // Bölüm başkanı servisten gelmez; ayardaki (Obis:DepartmentHeads) sicil, o birimin personelindeyse başkan olur
            var headSicil = heads.GetValueOrDefault(SelcukTestApi.NormalizeUnitCode(unit.Birimkod))
                            ?? heads.GetValueOrDefault(code);
            if (!string.IsNullOrWhiteSpace(headSicil) && !unit.Personel.Any(p => p.Sicil == headSicil.Trim()))
            {
                throw new InvalidOperationException("Ayarlanan bölüm başkanı sicili birimin personel listesinde yok (Obis:DepartmentHeads).");
            }
            departments.Add(new ObisDepartment(unit.Birimkod, unit.BirimAdi ?? unit.Birimkod, unit.Fakulte ?? "",
                string.IsNullOrWhiteSpace(headSicil) ? null : headSicil.Trim()));

            foreach (var person in unit.Personel)
            {
                var (firstName, lastName) = SelcukTestApi.SplitName(person.AdSoyad);
                advisors.TryAdd(person.Sicil, new ObisAdvisor(person.Sicil, person.Unvan, firstName, lastName, unit.Birimkod,
                    SelcukTestApi.StaffEmail(person.AdSoyad, staffDomain)));

                // Personel listesindeki sicil için servis öğrencisi yoksa boş liste döner; 404 beklenmez
                var advised = await Get<AdvisorStudentsDto>($"danisman/{Uri.EscapeDataString(person.Sicil)}/ogrenciler", "danışmanın öğrencileri")
                    ?? throw new InvalidOperationException("OBİS servisi personel listesindeki bir danışmanı bulamadı.");
                foreach (var s in advised.Ogrenciler)
                {
                    // Hata mesajlarında öğrenci numarası yer almaz: mesaj sistem yöneticisinin ekranında görünür
                    var status = SelcukTestApi.ParseStatus(s.OgrenimDurumu)
                        ?? throw new InvalidOperationException("OBİS servisi bilinmeyen bir öğrenim durumu döndürdü.");
                    var (sFirst, sLast) = SelcukTestApi.SplitName(s.AdSoyad);
                    students.TryAdd(s.OgrenciNo, new ObisStudent(
                        s.OgrenciNo, sFirst, sLast, unit.Birimkod, s.Sinif, status,
                        SelcukTestApi.StudentEmail(s.OgrenciNo, studentDomain),
                        EstimateEnrolledOn(s.Sinif, today),
                        // Servis dönemi tamamlanmamış 1. sınıflarda GANO'yu 0.00 verir: ortalama henüz yok sayılır
                        Gpa: s.Gano > 0 ? s.Gano : null,
                        TotalEcts: 0,
                        CanGraduate: s.MezunOlabilir));
                    // Danışmanlığın başlangıç tarihi servisten gelmez; senkronizasyon yalnızca yeni/değişen atamada kullanır
                    assignments.TryAdd(s.OgrenciNo, new ObisAdvisorAssignment(s.OgrenciNo, person.Sicil, today));
                }
            }
        }

        return new ObisSnapshot(departments, [.. advisors.Values], [.. students.Values], [], [], [.. assignments.Values]);
    }

    /// <summary>Kayıt tarihi servisten gelmez: sınıfa göre giriş yılının 1 Eylül'ü tahmin edilir.</summary>
    public static DateOnly EstimateEnrolledOn(int classYear, DateOnly today)
    {
        var currentStartYear = today.Month >= 9 ? today.Year : today.Year - 1;
        return new DateOnly(currentStartYear - Math.Max(0, classYear - 1), 9, 1);
    }

    /// <summary>GET isteği; 404'te null döner, diğer hatalarda kullanıcıya gösterilebilir bir mesajla hata fırlatır.</summary>
    private async Task<T?> GetAsync<T>(Uri path, string what, CancellationToken ct) where T : class
    {
        HttpResponseMessage response;
        try
        {
            response = await http.GetAsync(path, ct);
        }
        catch (HttpRequestException ex)
        {
            throw new InvalidOperationException($"OBİS servisine ulaşılamadı ({what}): {ex.Message}", ex);
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new InvalidOperationException($"OBİS servisi zamanında yanıt vermedi ({what}).", ex);
        }

        using (response)
        {
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                throw new InvalidOperationException("OBİS servisi isteği reddetti: servis anahtarı (Obis:Http:ApiKey) eksik veya hatalı.");
            }
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                throw new InvalidOperationException($"OBİS servisi çok fazla istek gönderildiğini bildirdi ({what}); bir süre sonra tekrar deneyin.");
            }
            if (!response.IsSuccessStatusCode)
            {
                throw new InvalidOperationException($"OBİS servisi hata döndürdü ({what}): HTTP {(int)response.StatusCode}.");
            }
            try
            {
                return await response.Content.ReadFromJsonAsync<T>(Json, ct)
                    ?? throw new InvalidOperationException($"OBİS servisi boş yanıt döndürdü ({what}).");
            }
            catch (JsonException ex)
            {
                throw new InvalidOperationException($"OBİS servisinin yanıtı okunamadı ({what}).", ex);
            }
        }
    }

    // Servisin JSON sözleşmesi (alan adları snake_case: ogrenci_no, ad_soyad, ...)
    private sealed record UnitStaffDto(string Birimkod, string? BirimAdi, string? Fakulte, int PersonelSayisi, List<StaffDto> Personel);
    private sealed record StaffDto(string Sicil, string Unvan, string AdSoyad, string UnvanAdSoyad);
    private sealed record AdvisorStudentsDto(string DanismanSicil, string? Danisman, int OgrenciSayisi, List<StudentDto> Ogrenciler);
    private sealed record StudentDto(
        string OgrenciNo, string AdSoyad, string Fakulte, string Bolum, int Sinif, decimal Gano,
        bool MezunOlabilir, string OgrenimDurumu, string Uyruk);
}
