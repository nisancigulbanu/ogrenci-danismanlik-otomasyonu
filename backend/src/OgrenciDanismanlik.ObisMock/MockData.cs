using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Obis;
using OgrenciDanismanlik.Infrastructure.Obis.Fake;
using OgrenciDanismanlik.Infrastructure.Obis.Http;

namespace OgrenciDanismanlik.ObisMock;

/// <summary>
/// Servisin sunduğu sahte veri. Aynı gün için her zaman aynı veri üretilir; üretim maliyetli olduğu için
/// gün değişene kadar bellekte tutulur. Veri <see cref="FakeObisDataSource"/>'tan üretilir ve okulun test servisinin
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

/// <summary>Personel: sicil yalnızca rakamdır (servisin kuralı: ^\d{1,10}$). E-posta servisten verilmez, yalnızca giriş için tutulur.</summary>
public sealed record MockStaff(string Sicil, string Unvan, string AdSoyad, string UnitCode, string Email)
{
    public string UnvanAdSoyad => $"{Unvan} {AdSoyad}";
}

/// <summary>Öğrenci ve danışmanının sicili. Servis yalnızca danışmanı olan öğrencileri bilir.</summary>
public sealed record MockStudent(ObisStudent Student, string AdvisorSicil);

/// <summary>Birim: OBİS bölümünün servisteki karşılığı. Ad "… Bölümü" biçimindedir.</summary>
public sealed record MockUnit(string Code, string Name, string Faculty);

/// <summary>Sahte verinin okul test servisindeki görünümü.</summary>
public sealed class TestApiData
{
    public const string StaffDomain = "selcuk.edu.tr";
    public const string StudentDomain = "ogr.selcuk.edu.tr";

    /// <summary>
    /// Danışmanlığı olmayan personel (araştırma görevlileri). Okul servisinde birim personeli danışmanlardan ibaret değildir;
    /// uygulamanın bunlarla nasıl davrandığı görülsün diye eklenir.
    /// </summary>
    private static readonly (string Sicil, string Unvan, string AdSoyad)[] ExtraStaff =
    [
        ("1101", "Arş. Gör.", "Zeynep Aydın"),
        ("1102", "Arş. Gör.", "Emre Şahin")
    ];

    public required IReadOnlyList<MockUnit> Units { get; init; }
    public required IReadOnlyList<MockStaff> Staff { get; init; }
    public required IReadOnlyDictionary<string, MockStudent> Students { get; init; }
    public required DateTimeOffset LoadedAt { get; init; }

    public static TestApiData Build(ObisSnapshot snapshot, DateTimeOffset loadedAt)
    {
        var units = snapshot.Departments
            .Select(d => new MockUnit(d.Code, d.Name.EndsWith(" Bölümü", StringComparison.Ordinal) ? d.Name : d.Name + " Bölümü", d.FacultyName))
            .ToList();

        var staff = snapshot.Advisors
            .Select(a => (Sicil: ToSicil(a.StaffCode), a.Title, AdSoyad: $"{a.FirstName} {a.LastName}", a.DepartmentCode))
            .Concat(snapshot.Departments.SelectMany(d => ExtraStaff.Select(x => (x.Sicil, Title: x.Unvan, x.AdSoyad, DepartmentCode: d.Code))))
            .Select(x => new MockStaff(x.Sicil, x.Title, x.AdSoyad, x.DepartmentCode, SelcukTestApi.StaffEmail(x.AdSoyad, StaffDomain)))
            .ToList();

        var byNumber = snapshot.Students.ToDictionary(s => s.StudentNumber);
        var students = snapshot.AdvisorAssignments
            .Where(a => byNumber.ContainsKey(a.StudentNumber))
            .ToDictionary(a => a.StudentNumber, a => new MockStudent(byNumber[a.StudentNumber], ToSicil(a.StaffCode)));

        return new TestApiData { Units = units, Staff = staff, Students = students, LoadedAt = loadedAt };
    }

    /// <summary>Uygulamanın sahte sicilleri harfle başlar (P1001); servis yalnızca rakam kabul eder (1001).</summary>
    public static string ToSicil(string staffCode) => new(staffCode.Where(char.IsAsciiDigit).ToArray());
}
