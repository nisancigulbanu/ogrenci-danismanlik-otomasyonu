using System.Text;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Obis;
using OgrenciDanismanlik.Infrastructure.Obis.Fake;

namespace OgrenciDanismanlik.ObisMock;

/// <summary>
/// Servisin sunduğu sahte veri. Aynı gün için her zaman aynı veri üretilir; üretim maliyetli olduğu için
/// gün değişene kadar bellekte tutulur. Veri <see cref="FakeObisDataSource"/>'tan üretilir ve okulun öğrenci API'sinin
/// gördüğü biçime (<see cref="TestApiData"/>) çevrilir.
/// </summary>
public sealed class MockData(IAppClock clock, TimeProvider time)
{
    private readonly Lock gate = new();
    private (DateOnly Day, TestApiData Data)? cache;

    public TestApiData Current
    {
        get
        {
            var today = clock.Today;
            lock (gate)
            {
                if (cache is not { } c || c.Day != today)
                {
                    cache = (today, TestApiData.Build(FakeObisDataSource.Generate(today), time.GetUtcNow()));
                }
                return cache.Value.Data;
            }
        }
    }
}

/// <summary>Danışman: servis sicil vermez, danışmanı e-postasıyla (giriş adı) tanır.</summary>
public sealed record MockStaff(string Unvan, string Ad, string Soyad, string UnitCode, string Email)
{
    public string UnvanAdSoyad => $"{Unvan} {Ad} {Soyad}";
}

/// <summary>Öğrenci ve danışmanının e-postası. Servis yalnızca danışmanı olan öğrencileri bilir.</summary>
public sealed record MockStudent(ObisStudent Student, string AdvisorEmail);

/// <summary>Bölüm (birim) ve başkanının e-postası (yoksa null).</summary>
public sealed record MockUnit(string Code, string Name, string Faculty, string? HeadEmail);

/// <summary>Sahte verinin okulun öğrenci API'sindeki görünümü.</summary>
public sealed class TestApiData
{
    public const string StaffDomain = "selcuk.edu.tr";
    public const string StudentDomain = "ogr.selcuk.edu.tr";

    public required IReadOnlyList<MockUnit> Units { get; init; }
    public required IReadOnlyList<MockStaff> Staff { get; init; }
    public required IReadOnlyDictionary<string, MockStudent> Students { get; init; }
    public required DateTimeOffset LoadedAt { get; init; }

    public static TestApiData Build(ObisSnapshot snapshot, DateTimeOffset loadedAt)
    {
        // Sahte kaynağın e-postaları (ayse.kaya@) okulun kuralına çevrilir: adın ilk harfi + soyad (akaya@)
        var emailByCode = snapshot.Advisors.ToDictionary(
            a => a.StaffCode, a => StaffEmail(a.FirstName, a.LastName), StringComparer.Ordinal);

        var units = snapshot.Departments
            .Select(d => new MockUnit(d.Code, d.Name, d.FacultyName,
                d.HeadStaffCode is { } head ? emailByCode.GetValueOrDefault(head) : null))
            .ToList();

        var staff = snapshot.Advisors
            .Select(a => new MockStaff(a.Title, a.FirstName, a.LastName, a.DepartmentCode, emailByCode[a.StaffCode]))
            .ToList();

        var byNumber = snapshot.Students.ToDictionary(s => s.StudentNumber);
        var students = snapshot.AdvisorAssignments
            .Where(a => byNumber.ContainsKey(a.StudentNumber) && emailByCode.ContainsKey(a.StaffCode))
            .ToDictionary(a => a.StudentNumber, a => new MockStudent(byNumber[a.StudentNumber], emailByCode[a.StaffCode]));

        return new TestApiData { Units = units, Staff = staff, Students = students, LoadedAt = loadedAt };
    }

    /// <summary>
    /// Okulun personel e-postası kuralı: adın ilk harfi + soyad, Türkçe karakterler ASCII'ye çevrilerek
    /// ("Ecrin Karaca" → ekaraca@selcuk.edu.tr). İki adlıda ilk adın ilk harfi alınır.
    /// </summary>
    public static string StaffEmail(string firstName, string lastName) =>
        $"{ToAscii(firstName.Trim()[..1])}{ToAscii(lastName.Trim())}@{StaffDomain}";

    private static string ToAscii(string value)
    {
        var sb = new StringBuilder();
        foreach (var ch in value)
        {
            var mapped = ch switch
            {
                'ç' or 'Ç' => 'c',
                'ğ' or 'Ğ' => 'g',
                'ı' or 'I' or 'İ' => 'i',
                'ö' or 'Ö' => 'o',
                'ş' or 'Ş' => 's',
                'ü' or 'Ü' => 'u',
                _ when char.IsAsciiLetterOrDigit(ch) => char.ToLowerInvariant(ch),
                _ => '\0'
            };
            if (mapped != '\0')
            {
                sb.Append(mapped);
            }
        }
        return sb.ToString();
    }
}
