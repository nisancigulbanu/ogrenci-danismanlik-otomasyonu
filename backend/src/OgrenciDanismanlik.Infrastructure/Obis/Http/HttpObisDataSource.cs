using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using OgrenciDanismanlik.Application.Obis;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Infrastructure.Obis.Http;

/// <summary>
/// OBİS web servisinden veri okuyan kaynak (geliştirmede sahte OBİS servisi, ObisMock). Yalnızca GET istekleri atar;
/// OBİS'e hiçbir zaman yazmaz. Sistemde tanımlı her bölüm kodu için:
/// bölüm → danışmanlar → her danışmanın öğrencileri + bölümün tüm öğrencileri → her öğrencinin akademik durumu.
/// Sonuç, senkronizasyon servisinin beklediği tek bir <see cref="ObisSnapshot"/>'a birleştirilir.
/// Herhangi bir istek başarısız olursa senkronizasyon hiç başlamaz (eksik veriyle öğrenciler pasife alınmasın).
/// </summary>
public sealed class HttpObisDataSource(HttpClient http, IOptionsMonitor<ObisOptions> options) : IObisDataSource
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public async Task<ObisSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default)
    {
        var settings = options.CurrentValue;
        var codes = settings.DepartmentCodes.Where(c => !string.IsNullOrWhiteSpace(c)).Select(c => c.Trim()).Distinct().ToList();
        if (codes.Count == 0)
        {
            throw new InvalidOperationException("Sistemde tanımlı bölüm kodu yok (Obis:DepartmentCodes).");
        }

        var departments = new List<ObisDepartment>();
        var advisors = new List<ObisAdvisor>();
        var basics = new Dictionary<string, (StudentDto Student, string DepartmentCode)>();
        var assignments = new List<ObisAdvisorAssignment>();
        var termResults = new List<ObisTermResult>();
        var enrollments = new List<ObisEnrollment>();

        foreach (var code in codes)
        {
            var department = await GetAsync<DepartmentDto>($"api/departments/{Uri.EscapeDataString(code)}", "bölüm bilgisi", cancellationToken)
                ?? throw new InvalidOperationException($"Bölüm kodu OBİS'te bulunamadı: {code}.");
            departments.Add(new ObisDepartment(department.Code, department.Name, department.FacultyName, department.HeadStaffCode));

            var departmentAdvisors = await GetListAsync<AdvisorDto>($"api/departments/{Uri.EscapeDataString(code)}/advisors", "danışman listesi", cancellationToken);
            advisors.AddRange(departmentAdvisors.Select(a =>
                new ObisAdvisor(a.StaffCode, a.Title, a.FirstName, a.LastName, department.Code, a.Email)));

            foreach (var s in await GetListAsync<StudentDto>($"api/departments/{Uri.EscapeDataString(code)}/students", "bölüm öğrenci listesi", cancellationToken))
            {
                basics[s.StudentNumber] = (s, department.Code);
            }

            // Danışman başına bir istek; danışman sayısı az olduğu için sırayla gider
            foreach (var advisor in departmentAdvisors)
            {
                var advisorStudents = await GetListAsync<AdvisorStudentDto>(
                    $"api/advisors/{Uri.EscapeDataString(advisor.StaffCode)}/students", "danışmanın öğrencileri", cancellationToken);
                foreach (var s in advisorStudents)
                {
                    basics.TryAdd(s.StudentNumber, (new StudentDto(s.StudentNumber, s.FirstName, s.LastName, s.Email, s.EnrolledOn), department.Code));
                    assignments.Add(new ObisAdvisorAssignment(s.StudentNumber, advisor.StaffCode, s.AdvisorStartDate));
                }
            }

            // Geçici: ders/not verisi (yol haritası 9. adımda kaldırılacak)
            termResults.AddRange((await GetListAsync<TermResultDto>($"api/legacy/departments/{Uri.EscapeDataString(code)}/term-results", "dönem sonuçları", cancellationToken))
                .Select(r => new ObisTermResult(r.StudentNumber, r.AcademicYear, r.Season, r.TermGpa, r.EctsEarned)));
            enrollments.AddRange((await GetListAsync<EnrollmentDto>($"api/legacy/departments/{Uri.EscapeDataString(code)}/enrollments", "ders kayıtları", cancellationToken))
                .Select(e => new ObisEnrollment(e.StudentNumber, e.CourseCode, e.AcademicYear, e.Season, e.LetterGrade, e.Status,
                    e.AttemptNumber, e.AbsenceCount, e.AbsenceLimit)));
        }

        var statuses = await GetAcademicStatusesAsync(basics.Keys, settings.Http.MaxParallelRequests, cancellationToken);
        var students = basics.Values
            .OrderBy(b => b.Student.StudentNumber, StringComparer.Ordinal)
            .Select(b =>
            {
                var a = statuses[b.Student.StudentNumber];
                return new ObisStudent(b.Student.StudentNumber, b.Student.FirstName, b.Student.LastName, b.DepartmentCode, a.ClassYear,
                    a.Status, b.Student.Email, b.Student.EnrolledOn, a.Gpa, a.TotalEcts,
                    a.EducationType, a.CanGraduate, a.HasDisciplinaryPenalty, a.ExceedsNormalDuration);
            })
            .ToList();

        var terms = (await GetListAsync<TermDto>("api/legacy/terms", "dönemler", cancellationToken))
            .Select(t => new ObisTerm(t.AcademicYear, t.Season, t.StartDate, t.EndDate)).ToList();
        var courses = (await GetListAsync<CourseDto>("api/legacy/courses", "dersler", cancellationToken))
            .Select(c => new ObisCourse(c.Code, c.Name, c.Credit, c.Ects)).ToList();

        return new ObisSnapshot(departments, advisors, students, terms, courses, termResults, enrollments, assignments);
    }

    /// <summary>Her öğrencinin akademik durumu; istekler sınırlı sayıda paralel gönderilir (servisi boğmamak için).</summary>
    private async Task<Dictionary<string, AcademicStatusDto>> GetAcademicStatusesAsync(
        IEnumerable<string> studentNumbers, int maxParallel, CancellationToken cancellationToken)
    {
        var result = new ConcurrentDictionary<string, AcademicStatusDto>();
        await Parallel.ForEachAsync(studentNumbers,
            new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, maxParallel), CancellationToken = cancellationToken },
            async (number, ct) =>
            {
                // Hata mesajında öğrenci numarası yer almaz: mesaj sistem yöneticisinin ekranında görünür
                result[number] = await GetAsync<AcademicStatusDto>(
                    $"api/students/{Uri.EscapeDataString(number)}/academic-status", "öğrenci akademik durumu", ct)
                    ?? throw new InvalidOperationException("OBİS servisi listedeki bir öğrencinin akademik durumunu bulamadı.");
            });
        return new Dictionary<string, AcademicStatusDto>(result);
    }

    private async Task<IReadOnlyList<T>> GetListAsync<T>(string path, string what, CancellationToken ct) =>
        await GetAsync<List<T>>(path, what, ct)
        ?? throw new InvalidOperationException($"OBİS servisinde istenen bölüm bulunamadı ({what}).");

    /// <summary>GET isteği; 404'te null döner, diğer hatalarda kullanıcıya gösterilebilir bir mesajla hata fırlatır.</summary>
    private async Task<T?> GetAsync<T>(string path, string what, CancellationToken ct) where T : class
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
            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                throw new InvalidOperationException("OBİS servisi isteği reddetti: servis anahtarı (Obis:Http:ApiKey) eksik veya hatalı.");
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

    // Servisin JSON sözleşmesi (alan adları büyük/küçük harf duyarsız eşlenir)
    private sealed record DepartmentDto(string Code, string Name, string FacultyName, string? HeadStaffCode);
    private sealed record AdvisorDto(string StaffCode, string Title, string FirstName, string LastName, string Email);
    private sealed record StudentDto(string StudentNumber, string FirstName, string LastName, string Email, DateOnly EnrolledOn);
    private sealed record AdvisorStudentDto(
        string StudentNumber, string FirstName, string LastName, string Email, DateOnly EnrolledOn, DateOnly AdvisorStartDate);
    private sealed record AcademicStatusDto(
        string StudentNumber, string DepartmentCode, StudentStatus Status, int ClassYear, EducationType EducationType,
        decimal? Gpa, int TotalEcts, bool CanGraduate, bool HasDisciplinaryPenalty, bool ExceedsNormalDuration);
    private sealed record TermDto(string AcademicYear, TermSeason Season, DateOnly StartDate, DateOnly EndDate);
    private sealed record CourseDto(string Code, string Name, int Credit, int Ects);
    private sealed record TermResultDto(string StudentNumber, string AcademicYear, TermSeason Season, decimal TermGpa, int EctsEarned);
    private sealed record EnrollmentDto(
        string StudentNumber, string CourseCode, string AcademicYear, TermSeason Season, string? LetterGrade,
        EnrollmentStatus Status, int AttemptNumber, int? AbsenceCount, int? AbsenceLimit);
}
