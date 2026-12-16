using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using OgrenciDanismanlik.Application.AdvisorAssignments;
using OgrenciDanismanlik.Application.Appointments;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Obis;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Infrastructure.Obis.Http;

/// <summary>
/// OBİS verisini okulun öğrenci API'sinin sözleşmesiyle (sürüm 2.1, <see cref="SelcukTestApi"/>) okur. Geliştirmede aynı
/// sözleşmeyi sunan sahte OBİS servisine (ObisMock) bağlanır. Yalnızca GET istekleri atar; OBİS'e hiçbir zaman yazmaz.
/// Sıra: bölüm ayarları (ad, fakülte, bölüm başkanı) → sistemde tanımlı her birimin danışmanları → her danışmanın
/// öğrencileri. İstekler sırayla ve aralarında bekleme bırakılarak gönderilir (servisi boğmamak için).
/// Herhangi bir istek başarısız olursa senkronizasyon hiç başlamaz (eksik veriyle öğrenciler pasife alınmasın).
///
/// Servis sicil vermez: danışman e-postasıyla tanınır, uygulamadaki anahtarı e-postanın "@" öncesidir
/// (<see cref="SelcukTestApi.StaffKey"/>). Servisin vermediği bilgiler (plan: docs/planlar/9.1-okul-api-v2.md):
/// öğrenci e-postası (numaradan türetilir), kayıt tarihi (sınıftan tahmin edilir), "mezun olabilir", disiplin cezası,
/// normal süreyi aşma, dönemler ve dönem sonuçları, danışmanlığın başlangıç tarihi (ilk görüldüğü gün sayılır).
/// </summary>
public sealed class HttpObisDataSource(
    HttpClient http, IOptionsMonitor<ObisOptions> options, IAppClock clock, IObisSourceSelector? selector = null,
    IObisConnectionProvider? connection = null) : IObisDataSource
{
    /// <summary>Servis anahtarının gönderildiği başlık.</summary>
    public const string ApiKeyHeader = "X-Api-Key";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    private const string DefaultStudentDomain = "ogr.selcuk.edu.tr";

    /// <summary>Advisors.StaffCode sütununun uzunluğu (AdvisorConfiguration).</summary>
    private const int MaxStaffKeyLength = 30;

    public async Task<ObisSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default)
    {
        var settings = options.CurrentValue;
        var target = await ResolveAsync(settings, cancellationToken);
        var codes = target.DepartmentCodes.Where(c => !string.IsNullOrWhiteSpace(c))
            .Select(SelcukTestApi.NormalizeUnitCode).Distinct().ToList();
        if (codes.Count == 0)
        {
            throw new InvalidOperationException("Sistemde tanımlı bölüm kodu yok (OBİS bağlantı ayarları ya da Obis:DepartmentCodes).");
        }

        var studentDomain = string.IsNullOrWhiteSpace(settings.StudentEmailDomain) ? DefaultStudentDomain : settings.StudentEmailDomain.Trim();
        var delay = TimeSpan.FromMilliseconds(Math.Max(0, target.RequestDelayMilliseconds));
        // Ayardaki başkan (birim kodu → e-posta ya da kullanıcı adı) servisin verdiğinin önüne geçer
        var configuredHeads = target.DepartmentHeads
            .Where(h => !string.IsNullOrWhiteSpace(h.Value))
            .ToDictionary(h => SelcukTestApi.NormalizeUnitCode(h.Key), h => h.Value.Trim());
        var baseUri = target.BaseUri;
        var today = clock.Today;
        var firstRequest = true;

        async Task<T?> Get<T>(string path, string what) where T : class
        {
            if (!firstRequest && delay > TimeSpan.Zero)
            {
                await Task.Delay(delay, cancellationToken);
            }
            firstRequest = false;
            return await GetAsync<T>(baseUri is null ? new Uri(path, UriKind.Relative) : new Uri(baseUri, path), what,
                target.ApiKey, target.TimeoutSeconds, cancellationToken);
        }

        // 1) Bölüm ayarları: tüm bölümlerin adı, fakültesi ve başkanı tek istekte gelir
        var settingsDto = await Get<SettingsDto>("ayarlar", "bölüm ayarları")
            ?? throw new InvalidOperationException("OBİS servisi bölüm ayarlarını vermedi (ayarlar).");
        var unitSettings = settingsDto.Bolumler
            .GroupBy(b => SelcukTestApi.NormalizeUnitCode(b.Birimkod))
            .ToDictionary(g => g.Key, g => g.First());

        var departments = new List<ObisDepartment>();
        var advisors = new Dictionary<string, ObisAdvisor>(StringComparer.OrdinalIgnoreCase);
        var advisorEmails = new List<string>();

        // 2) Her birimin danışmanları (e-postası olmayan danışman, henüz eşleştirilmemiş demektir: giriş yapamaz, atlanır)
        foreach (var code in codes)
        {
            var unit = await Get<UnitAdvisorsDto>($"birim/{Uri.EscapeDataString(code)}/danismanlar", "bölümün danışmanları")
                ?? throw new InvalidOperationException($"Bölüm kodu OBİS'te bulunamadı: {code}.");
            var unitCode = SelcukTestApi.NormalizeUnitCode(unit.Birimkod);
            unitSettings.TryGetValue(unitCode, out var unitSetting);

            foreach (var a in unit.Danismanlar.Where(a => !string.IsNullOrWhiteSpace(a.Eposta)))
            {
                var key = AddAdvisor(advisors, a.UnvanAdSoyad, a.Eposta!, unitCode);
                if (key is not null)
                {
                    advisorEmails.Add(a.Eposta!.Trim());
                }
            }

            // Başkan: önce ayar, sonra servis. Danışman listesinde yoksa (öğrencisi olmayan başkan) personel olarak eklenir.
            string? headKey = null;
            if (configuredHeads.GetValueOrDefault(unitCode) is { } configured)
            {
                headKey = SelcukTestApi.StaffKey(configured);
                if (!advisors.ContainsKey(headKey))
                {
                    throw new InvalidOperationException("Ayarlanan bölüm başkanı bölümün danışmanları arasında yok (Obis:DepartmentHeads).");
                }
            }
            else if (!string.IsNullOrWhiteSpace(unitSetting?.BolumBaskaniEposta))
            {
                headKey = AddAdvisor(advisors, unitSetting.BolumBaskani ?? "", unitSetting.BolumBaskaniEposta, unitCode)
                          ?? SelcukTestApi.StaffKey(unitSetting.BolumBaskaniEposta);
            }

            departments.Add(new ObisDepartment(unitCode,
                FirstNonEmpty(unit.Bolum, unitSetting?.Bolum, unitCode), FirstNonEmpty(unit.Fakulte, unitSetting?.Fakulte, ""), headKey));
        }

        // 3) Her danışmanın öğrencileri. Yalnızca sistemde tanımlı bölümlerin öğrencileri alınır; birim kodu boşsa
        //    danışmanın bölümü sayılır.
        var students = new Dictionary<string, ObisStudent>(StringComparer.Ordinal);
        var assignments = new Dictionary<string, ObisAdvisorAssignment>(StringComparer.Ordinal);
        var codeSet = departments.Select(d => d.Code).ToHashSet(StringComparer.Ordinal);
        foreach (var email in advisorEmails.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var advisor = advisors[SelcukTestApi.StaffKey(email)];
            var advised = await Get<AdvisorStudentsDto>($"danisman/{Uri.EscapeDataString(email)}", "danışmanın öğrencileri")
                ?? throw new InvalidOperationException("OBİS servisi bölümün danışman listesindeki bir danışmanı bulamadı.");
            foreach (var s in advised.Ogrenciler)
            {
                var departmentCode = string.IsNullOrWhiteSpace(s.Birimkod) ? advisor.DepartmentCode : SelcukTestApi.NormalizeUnitCode(s.Birimkod);
                if (!codeSet.Contains(departmentCode))
                {
                    continue;
                }
                // Hata mesajlarında öğrenci numarası yer almaz: mesaj sistem yöneticisinin ekranında görünür.
                // Durum metni kişisel veri değildir; hangi değerin tanınmadığı yazılır ki eşleme eklenebilsin.
                var status = SelcukTestApi.ParseStatus(s.OgrenimDurumu)
                    ?? throw new InvalidOperationException($"OBİS servisi bilinmeyen bir öğrenim durumu döndürdü: \"{s.OgrenimDurumu}\".");
                var educationType = SelcukTestApi.ParseEducationType(s.OgretimTuru)
                    ?? throw new InvalidOperationException($"OBİS servisi bilinmeyen bir öğretim türü döndürdü: \"{s.OgretimTuru}\".");
                students.TryAdd(s.OgrenciNo, new ObisStudent(
                    s.OgrenciNo, s.Ad.Trim(), s.Soyad.Trim(), departmentCode, s.Sinif, status,
                    SelcukTestApi.StudentEmail(s.OgrenciNo, studentDomain),
                    EstimateEnrolledOn(s.Sinif, today),
                    // Servis dönemi tamamlanmamış 1. sınıflarda GANO'yu 0.00 verir: ortalama henüz yok sayılır
                    Gpa: s.Gano > 0 ? s.Gano : null,
                    // AKTS kesirli gelebilir (112.5); uygulama tam sayı tutar, aşağı yuvarlanır
                    TotalEcts: (int)Math.Floor(Math.Max(0, s.Akts)),
                    EducationType: educationType));
                // Danışmanlığın başlangıç tarihi servisten gelmez; yalnızca kaydı süren öğrencilere aktif atama açılır.
                // Kaydı bitmiş öğrenci (mezun vb.) danışmanın listesinde geliyorsa bu, son danışmanıdır: kapalı dönem
                // olarak bildirilir (Arşiv, Salı revizyonu madde 2).
                assignments.TryAdd(s.OgrenciNo, AdvisorAssignmentRules.IsEnrolledStatus(status)
                    ? new ObisAdvisorAssignment(s.OgrenciNo, advisor.StaffCode, today)
                    : new ObisAdvisorAssignment(s.OgrenciNo, advisor.StaffCode, EstimateEnrolledOn(s.Sinif, today), EndDate: today));
            }
        }

        // Servis dönem tablosu vermediği için güncel dönem akademik takvim kuralından üretilir (GANO uyarıları çalışsın diye)
        var currentTermKey = AvailabilityTermRules.ForDate(today, []);
        var currentTermSpan = AvailabilityTermRules.Span(currentTermKey, []);
        var terms = new List<ObisTerm> { new(currentTermKey.AcademicYear, currentTermKey.Season, currentTermSpan.Start, currentTermSpan.End) };

        return new ObisSnapshot(departments, [.. advisors.Values], [.. students.Values], terms, [], [.. assignments.Values]);
    }

    /// <summary>Danışmanı (ya da başkanı) ekler; aynı kişi zaten varsa dokunmaz. Anahtarı döner.</summary>
    private static string? AddAdvisor(Dictionary<string, ObisAdvisor> advisors, string titledName, string email, string unitCode)
    {
        var key = SelcukTestApi.StaffKey(email);
        if (key.Length == 0)
        {
            return null;
        }
        if (key.Length > MaxStaffKeyLength)
        {
            throw new InvalidOperationException($"OBİS servisindeki bir personel e-postasının kullanıcı adı {MaxStaffKeyLength} karakterden uzun.");
        }
        var (title, first, last) = SelcukTestApi.SplitTitledName(titledName);
        advisors.TryAdd(key, new ObisAdvisor(key, title, first, last, unitCode, email.Trim().ToLowerInvariant()));
        return key;
    }

    private static string FirstNonEmpty(params string?[] values) => values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))?.Trim() ?? "";

    /// <summary>
    /// Bağlantı: sağlayıcı varsa (uygulamada her zaman) panel / seçili kaynak / ayar dosyası sırasıyla; yoksa (birim
    /// testleri) ayar dosyası ve HttpClient'ın kendi adresi.
    /// </summary>
    private async Task<ObisConnection> ResolveAsync(ObisOptions settings, CancellationToken ct)
    {
        if (connection is not null)
        {
            var resolved = await connection.GetAsync(ct);
            return resolved.BaseUri is null && http.BaseAddress is null
                ? throw new InvalidOperationException("OBİS servis adresi tanımlı değil; OBİS bağlantısı sayfasından girin.")
                : resolved;
        }
        var selected = selector?.Current;
        return new ObisConnection(selector?.BaseUri, null,
            selected is { DepartmentCodes.Count: > 0 } ? selected.DepartmentCodes : settings.DepartmentCodes,
            selected?.RequestDelayMilliseconds ?? settings.Http.RequestDelayMilliseconds, 0,
            selected is { DepartmentHeads.Count: > 0 } ? selected.DepartmentHeads : settings.DepartmentHeads);
    }

    /// <summary>Kayıt tarihi servisten gelmez: sınıfa göre giriş yılının 1 Eylül'ü tahmin edilir.</summary>
    public static DateOnly EstimateEnrolledOn(int classYear, DateOnly today)
    {
        var currentStartYear = today.Month >= 9 ? today.Year : today.Year - 1;
        return new DateOnly(currentStartYear - Math.Max(0, classYear - 1), 9, 1);
    }

    /// <summary>GET isteği; 404'te null döner, diğer hatalarda kullanıcıya gösterilebilir bir mesajla hata fırlatır.</summary>
    private async Task<T?> GetAsync<T>(Uri path, string what, string? apiKey, int timeoutSeconds, CancellationToken outer) where T : class
    {
        // Zaman aşımı panelden değişebildiği için istek başına uygulanır (0: HttpClient'ın kendi süresi)
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(outer);
        if (timeoutSeconds > 0)
        {
            timeout.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));
        }
        var ct = timeout.Token;
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (!string.IsNullOrEmpty(apiKey))
        {
            request.Headers.Add(ApiKeyHeader, apiKey);
        }
        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, ct);
        }
        catch (HttpRequestException ex)
        {
            throw new InvalidOperationException($"OBİS servisine ulaşılamadı ({what}): {ex.Message}", ex);
        }
        catch (TaskCanceledException ex) when (!outer.IsCancellationRequested)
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
                throw new InvalidOperationException("OBİS servisi isteği reddetti: servis anahtarı (OBİS bağlantı ayarları) eksik veya hatalı.");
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
            catch (TaskCanceledException ex) when (!outer.IsCancellationRequested)
            {
                throw new InvalidOperationException($"OBİS servisi zamanında yanıt vermedi ({what}).", ex);
            }
        }
    }

    // Servisin JSON sözleşmesi (alan adları snake_case: ogrenci_no, unvan_ad_soyad, ...). Kullanılmayan alanlar
    // (cinsiyet, okul türü, uyruk, öğrenci sayıları) okunmaz.
    private sealed record SettingsDto(List<UnitSettingDto> Bolumler);
    private sealed record UnitSettingDto(string Birimkod, string? Bolum, string? Fakulte, string? BolumBaskani, string? BolumBaskaniEposta);
    private sealed record UnitAdvisorsDto(string Birimkod, string? Bolum, string? Fakulte, List<UnitAdvisorDto> Danismanlar);
    private sealed record UnitAdvisorDto(string UnvanAdSoyad, string? Eposta);
    private sealed record AdvisorStudentsDto(string? UnvanAdSoyad, string? Eposta, List<StudentDto> Ogrenciler);
    private sealed record StudentDto(
        string OgrenciNo, string Ad, string Soyad, string? Birimkod, string? OgretimTuru, int Sinif, decimal Gano,
        decimal Akts, string OgrenimDurumu);
}
