using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Obis;
using Scalar.AspNetCore;

namespace OgrenciDanismanlik.ObisMock;

/// <summary>
/// Sahte OBİS web servisi. Okulun gerçek servisi olmadığı için onun yerine geçer; uygulama verisini buradan
/// HTTP ile çeker (HttpObisDataSource). Yalnızca okuma uçları vardır: OBİS'e hiçbir zaman yazılmaz.
/// Giriş noktası açık bir sınıftır (üst düzey Program değil); testler API'nin Program sınıfıyla karışmasın diye.
/// </summary>
public class ObisMockApp
{
    public const string ApiKeyHeader = "X-Api-Key";

    public static void Main(string[] args) => Build(WebApplication.CreateBuilder(args)).Run();

    public static WebApplication Build(WebApplicationBuilder builder)
    {
        builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
        builder.Services.AddOpenApi();
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<IAppClock>(sp => AppClock.Turkey(sp.GetRequiredService<TimeProvider>()));
        builder.Services.AddSingleton<MockData>();

        var app = builder.Build();
        app.MapOpenApi();
        app.MapScalarApiReference();

        // Servis anahtarı tanımlıysa her istekte "X-Api-Key" başlığı zorunludur (gerçek servis de bir anahtar isteyecektir)
        var apiKey = app.Configuration["ObisMock:ApiKey"];
        if (!string.IsNullOrEmpty(apiKey))
        {
            app.Use(async (context, next) =>
            {
                if (context.Request.Path.StartsWithSegments("/api") &&
                    !FixedTimeEquals(context.Request.Headers[ApiKeyHeader].ToString(), apiKey))
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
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
        var api = app.MapGroup("/api");

        // Bölüm bilgisi (bölüm başkanının sicili dahil)
        api.MapGet("/departments/{code}", (string code, MockData data) =>
            FindDepartment(data.Snapshot, code) is { } d
                ? Results.Ok(new DepartmentResponse(d.Code, d.Name, d.FacultyName, d.HeadStaffCode))
                : Results.NotFound());

        // Bölüm koduna göre danışman listesi
        api.MapGet("/departments/{code}/advisors", (string code, MockData data) =>
        {
            var snapshot = data.Snapshot;
            if (FindDepartment(snapshot, code) is not { } d)
            {
                return Results.NotFound();
            }
            return Results.Ok(snapshot.Advisors.Where(a => a.DepartmentCode == d.Code)
                .Select(a => new AdvisorResponse(a.StaffCode, a.Title, a.FirstName, a.LastName, a.Email)));
        });

        // Bölümün tüm öğrencileri: danışmanı henüz atanmamış yeni kayıtlar yalnızca buradan görünür
        api.MapGet("/departments/{code}/students", (string code, MockData data) =>
        {
            var snapshot = data.Snapshot;
            if (FindDepartment(snapshot, code) is not { } d)
            {
                return Results.NotFound();
            }
            return Results.Ok(snapshot.Students.Where(s => s.DepartmentCode == d.Code)
                .Select(s => new StudentResponse(s.StudentNumber, s.FirstName, s.LastName, s.Email, s.EnrolledOn)));
        });

        // Danışman sicil numarasına göre o danışmanın öğrencileri
        api.MapGet("/advisors/{staffCode}/students", (string staffCode, MockData data) =>
        {
            var snapshot = data.Snapshot;
            if (!snapshot.Advisors.Any(a => a.StaffCode == staffCode))
            {
                return Results.NotFound();
            }
            var students = snapshot.Students.ToDictionary(s => s.StudentNumber);
            return Results.Ok(snapshot.AdvisorAssignments.Where(a => a.StaffCode == staffCode)
                .Select(a => (Student: students[a.StudentNumber], a.StartDate))
                .Select(x => new AdvisorStudentResponse(
                    x.Student.StudentNumber, x.Student.FirstName, x.Student.LastName, x.Student.Email, x.Student.EnrolledOn, x.StartDate)));
        });

        // Öğrenci akademik durumu
        api.MapGet("/students/{studentNumber}/academic-status", (string studentNumber, MockData data) =>
            data.Snapshot.Students.FirstOrDefault(s => s.StudentNumber == studentNumber) is { } s
                ? Results.Ok(new AcademicStatusResponse(s.StudentNumber, s.DepartmentCode, s.Status, s.ClassYear, s.EducationType,
                    s.Gpa, s.TotalEcts, s.CanGraduate, s.HasDisciplinaryPenalty, s.ExceedsNormalDuration))
                : Results.NotFound());

        // Kimlik doğrulama: kurumsal e-posta + şifre → yalnızca true/false. Şifre hiçbir yere yazılmaz ve loglanmaz.
        // Sahte serviste herkesin şifresi aynıdır (ObisMock:Password); bilinmeyen e-posta veya yanlış şifre false döner.
        // Danışman ve öğrenci dışındaki personel (ör. sistem yöneticisi) "ObisMock:ExtraStaffEmails" ile tanıtılır.
        api.MapPost("/auth/verify", (VerifyCredentialsRequest request, MockData data, IConfiguration configuration) =>
        {
            var password = configuration["ObisMock:Password"];
            var email = request.Email?.Trim();
            if (string.IsNullOrEmpty(password) || string.IsNullOrEmpty(email) || request.Password is null)
            {
                return Results.Ok(new VerifyCredentialsResponse(false));
            }
            var snapshot = data.Snapshot;
            var extraStaff = configuration.GetSection("ObisMock:ExtraStaffEmails").Get<string[]>() ?? [];
            var known = snapshot.Advisors.Any(a => string.Equals(a.Email, email, StringComparison.OrdinalIgnoreCase))
                || snapshot.Students.Any(s => string.Equals(s.Email, email, StringComparison.OrdinalIgnoreCase))
                || extraStaff.Any(e => string.Equals(e, email, StringComparison.OrdinalIgnoreCase));
            return Results.Ok(new VerifyCredentialsResponse(known & FixedTimeEquals(request.Password, password)));
        });

        // Geçici uçlar: dönem, ders ve ders kayıtları (yol haritası 9. adımda kaldırılacak)
        var legacy = api.MapGroup("/legacy");
        legacy.MapGet("/terms", (MockData data) => data.Snapshot.Terms
            .Select(t => new LegacyTermResponse(t.AcademicYear, t.Season, t.StartDate, t.EndDate)));
        legacy.MapGet("/courses", (MockData data) => data.Snapshot.Courses
            .Select(c => new LegacyCourseResponse(c.Code, c.Name, c.Credit, c.Ects)));
        legacy.MapGet("/departments/{code}/term-results", (string code, MockData data) =>
        {
            var snapshot = data.Snapshot;
            var numbers = DepartmentStudentNumbers(snapshot, code);
            return numbers is null
                ? Results.NotFound()
                : Results.Ok(snapshot.TermResults.Where(r => numbers.Contains(r.StudentNumber))
                    .Select(r => new LegacyTermResultResponse(r.StudentNumber, r.AcademicYear, r.Season, r.TermGpa, r.EctsEarned)));
        });
        legacy.MapGet("/departments/{code}/enrollments", (string code, MockData data) =>
        {
            var snapshot = data.Snapshot;
            var numbers = DepartmentStudentNumbers(snapshot, code);
            return numbers is null
                ? Results.NotFound()
                : Results.Ok(snapshot.Enrollments.Where(e => numbers.Contains(e.StudentNumber))
                    .Select(e => new LegacyEnrollmentResponse(e.StudentNumber, e.CourseCode, e.AcademicYear, e.Season,
                        e.LetterGrade, e.Status, e.AttemptNumber, e.AbsenceCount, e.AbsenceLimit)));
        });
    }

    private static ObisDepartment? FindDepartment(ObisSnapshot snapshot, string code) =>
        snapshot.Departments.FirstOrDefault(d => d.Code == code);

    private static HashSet<string>? DepartmentStudentNumbers(ObisSnapshot snapshot, string code) =>
        FindDepartment(snapshot, code) is null
            ? null
            : snapshot.Students.Where(s => s.DepartmentCode == code).Select(s => s.StudentNumber).ToHashSet();

    /// <summary>Sabit süreli karşılaştırma: yanıt süresinden şifrenin/anahtarın ne kadarının doğru olduğu anlaşılamaz.</summary>
    private static bool FixedTimeEquals(string given, string expected) =>
        CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(Encoding.UTF8.GetBytes(given)), SHA256.HashData(Encoding.UTF8.GetBytes(expected)));
}
