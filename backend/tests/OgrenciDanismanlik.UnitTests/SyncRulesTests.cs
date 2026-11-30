using OgrenciDanismanlik.Application.Notifications;
using OgrenciDanismanlik.Application.Obis;
using OgrenciDanismanlik.Domain.Enums;
using OgrenciDanismanlik.Infrastructure.Obis.Fake;

namespace OgrenciDanismanlik.UnitTests;

/// <summary>OBİS verisinin yazılmadan önce doğrulanması (rapor 8.6 adım 4).</summary>
public class ObisSnapshotValidatorTests
{
    private static ObisSnapshot Valid() => new(
        Departments: [new("331100", "Bilgisayar Mühendisliği", "Teknoloji Fakültesi", "A1")],
        Advisors: [new("A1", "Dr. Öğr. Üyesi", "Ayşe", "Kaya", "331100", "ayse.kaya@selcuk.edu.tr")],
        Students:
        [
            new("220201034", "Mehmet", "Yılmaz", "331100", 3, StudentStatus.Active, "220201034@ogr.selcuk.edu.tr", new DateOnly(2022, 9, 1), 1.84m, 120),
            new("230201012", "Elif", "Şahin", "331100", 2, StudentStatus.Erasmus, "230201012@ogr.selcuk.edu.tr", new DateOnly(2023, 9, 1), null, 0,
                EducationType.Evening, CanGraduate: false, HasDisciplinaryPenalty: true, ExceedsNormalDuration: false)
        ],
        Terms: [new("2026-2027", TermSeason.Fall, new DateOnly(2026, 9, 15), new DateOnly(2027, 1, 20))],
        Courses: [new("BM305", "Veritabanı", 4, 6)],
        TermResults: [new("220201034", "2026-2027", TermSeason.Fall, 1.70m, 24)],
        Enrollments:
        [
            // Sınırı aşan devamsızlık geçerli veridir
            new("220201034", "BM305", "2026-2027", TermSeason.Fall, null, EnrollmentStatus.Enrolled, 2, 6, 4),
            new("230201012", "BM305", "2026-2027", TermSeason.Fall, null, EnrollmentStatus.Enrolled, 1, null, null)
        ],
        AdvisorAssignments: [new("220201034", "A1", new DateOnly(2022, 9, 1)), new("230201012", "A1", new DateOnly(2023, 9, 1))]);

    private static readonly ObisEmailDomains Selcuk = new("selcuk.edu.tr", "ogr.selcuk.edu.tr");

    [Fact]
    public void Valid_snapshot_has_no_errors()
    {
        Assert.Empty(ObisSnapshotValidator.Validate(Valid()));
        Assert.Empty(ObisSnapshotValidator.Validate(Valid(), Selcuk));
    }

    [Fact]
    public void Fake_source_data_is_valid() =>
        Assert.Empty(ObisSnapshotValidator.Validate(FakeObisDataSource.Generate(new DateOnly(2026, 11, 22)), Selcuk));

    [Theory]
    [InlineData("331100", true)]
    [InlineData("000001", true)]
    [InlineData("BM", false)]
    [InlineData("33110", false)]
    [InlineData("3311000", false)]
    [InlineData("33110A", false)]
    [InlineData(" 331100", false)]
    [InlineData(null, false)]
    public void Department_code_must_be_six_digits(string? code, bool valid) =>
        Assert.Equal(valid, ObisSnapshotValidator.IsDepartmentCode(code));

    [Fact]
    public void Invalid_department_code_is_reported()
    {
        var s = Valid();
        s = s with { Departments = [s.Departments[0] with { Code = "BM" }] };

        Assert.Contains("Bölüm: 1 kayıtta bölüm kodu 6 haneli değil", ObisSnapshotValidator.Validate(s));
    }

    [Fact]
    public void Email_domains_are_checked_only_when_configured()
    {
        var s = Valid();
        s = s with
        {
            Advisors = [s.Advisors[0] with { Email = "ayse.kaya@ornek.edu.tr" }],
            Students =
            [
                s.Students[0] with { Email = "220201034@ogr.ornek.edu.tr" },     // yanlış alan adı
                s.Students[1] with { Email = "elif.sahin@ogr.selcuk.edu.tr" }    // doğru alan adı, numara yok
            ]
        };

        Assert.Empty(ObisSnapshotValidator.Validate(s));

        var errors = ObisSnapshotValidator.Validate(s, Selcuk);
        Assert.Contains("Danışman: 1 kayıtta e-posta @selcuk.edu.tr ile bitmiyor", errors);
        Assert.Contains("Öğrenci: 2 kayıtta e-posta ogrencino@ogr.selcuk.edu.tr biçiminde değil", errors);
    }

    [Fact]
    public void Department_head_must_be_an_advisor_of_that_department()
    {
        var s = Valid();
        var other = new ObisDepartment("331200", "Elektrik-Elektronik Mühendisliği", "Teknoloji Fakültesi");
        s = s with { Departments = [s.Departments[0] with { HeadStaffCode = "A9" }, other with { HeadStaffCode = "A1" }] };

        // A9 hiç yok; A1 var ama başka bölümün danışmanı
        Assert.Contains("Bölüm: 2 kayıtta bölüm başkanı o bölümün danışmanı değil", ObisSnapshotValidator.Validate(s));
    }

    [Fact]
    public void Unknown_enum_values_are_reported()
    {
        var s = Valid();
        s = s with { Students = [s.Students[0] with { Status = (StudentStatus)99, EducationType = (EducationType)7 }, s.Students[1]] };

        var errors = ObisSnapshotValidator.Validate(s);
        Assert.Contains("Öğrenci: 1 kayıtta durum değeri bilinmiyor", errors);
        Assert.Contains("Öğrenci: 1 kayıtta öğretim türü bilinmiyor", errors);
    }

    [Fact]
    public void Required_fields_and_duplicates()
    {
        var s = Valid();
        s = s with
        {
            Students = [.. s.Students, s.Students[0] with { FirstName = " " }],
            Courses = [.. s.Courses, new("bm305", "Kopya", 3, 5)]
        };

        var errors = ObisSnapshotValidator.Validate(s);

        Assert.Contains("Öğrenci: 1 kayıtta zorunlu alan boş", errors);
        Assert.Contains("Öğrenci: 1 kayıtta öğrenci numarası tekrar ediyor", errors);
        // Büyük/küçük harf farkı aynı kod sayılır
        Assert.Contains("Ders: 1 kayıtta ders kodu tekrar ediyor", errors);
    }

    [Fact]
    public void Ranges_and_formats()
    {
        var s = Valid();
        s = s with
        {
            Students =
            [
                s.Students[0] with { ClassYear = 0, Gpa = 4.01m },
                s.Students[1] with { ClassYear = 8, TotalEcts = -1, Email = "eposta-degil" }
            ],
            Terms = [s.Terms[0] with { EndDate = s.Terms[0].StartDate }],
            Enrollments = [s.Enrollments[0] with { AttemptNumber = 0, AbsenceCount = -1 }, s.Enrollments[1]]
        };

        var errors = ObisSnapshotValidator.Validate(s);

        Assert.Contains("Öğrenci: 2 kayıtta sınıf 1–7 dışında", errors);
        Assert.Contains("Öğrenci: 1 kayıtta GANO 0–4 dışında", errors);
        Assert.Contains("Öğrenci: 1 kayıtta AKTS negatif", errors);
        Assert.Contains("Öğrenci: 1 kayıtta e-posta biçimi geçersiz", errors);
        Assert.Contains("Dönem: 1 kayıtta başlangıç tarihi bitişten önce değil", errors);
        Assert.Contains("Ders kaydı: 1 kayıtta alış sayısı 1'den küçük", errors);
        Assert.Contains("Ders kaydı: 1 kayıtta devamsızlık veya sınırı negatif", errors);
    }

    [Fact]
    public void Unknown_references()
    {
        var s = Valid();
        s = s with
        {
            Advisors = [s.Advisors[0] with { DepartmentCode = "EE" }],
            Enrollments = [.. s.Enrollments, new("999", "YOK1", "2030-2031", TermSeason.Spring, null, EnrollmentStatus.Enrolled, 1, 0, 4)],
            AdvisorAssignments = [.. s.AdvisorAssignments.Skip(1), new("220201034", "A9", new DateOnly(2022, 9, 1))]
        };

        var errors = ObisSnapshotValidator.Validate(s);

        Assert.Contains("Danışman: 1 kayıtta bölüm kodu bilinmiyor", errors);
        Assert.Contains("Ders kaydı: 1 kayıtta öğrenci bilinmiyor", errors);
        Assert.Contains("Ders kaydı: 1 kayıtta ders bilinmiyor", errors);
        Assert.Contains("Ders kaydı: 1 kayıtta dönem bilinmiyor", errors);
        Assert.Contains("Danışman eşleşmesi: 1 kayıtta danışman bilinmiyor", errors);
    }

    [Fact]
    public void Messages_contain_no_personal_data_and_summary_is_limited()
    {
        var s = Valid();
        s = s with { Students = [.. s.Students, s.Students[0]] };

        var errors = ObisSnapshotValidator.Validate(s);
        var summary = ObisSnapshotValidator.Summarize(errors);

        Assert.DoesNotContain("220201034", summary);
        Assert.DoesNotContain("Mehmet", summary);
        var many = Enumerable.Range(1, 13).Select(i => $"Kural {i}").ToList();
        Assert.EndsWith("Kural 10; ve 3 hata daha.", ObisSnapshotValidator.Summarize(many));
    }
}

public class SyncScheduleTests
{
    private static readonly TimeZoneInfo Istanbul = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
    private static readonly TimeOnly TwoAm = new(2, 0);

    [Fact]
    public void Before_the_hour_runs_today()
    {
        // İstanbul 01:30 = 22:30 UTC (önceki gün)
        var next = SyncSchedule.NextRunUtc(new DateTime(2026, 11, 21, 22, 30, 0, DateTimeKind.Utc), TwoAm, Istanbul);
        Assert.Equal(new DateTime(2026, 11, 21, 23, 0, 0, DateTimeKind.Utc), next);
    }

    [Fact]
    public void At_or_after_the_hour_runs_tomorrow()
    {
        Assert.Equal(new DateTime(2026, 11, 22, 23, 0, 0),
            SyncSchedule.NextRunUtc(new DateTime(2026, 11, 21, 23, 0, 0, DateTimeKind.Utc), TwoAm, Istanbul));
        Assert.Equal(new DateTime(2026, 11, 22, 23, 0, 0),
            SyncSchedule.NextRunUtc(new DateTime(2026, 11, 22, 9, 15, 0, DateTimeKind.Utc), TwoAm, Istanbul));
    }

    [Fact]
    public void Uses_the_application_time_zone()
    {
        var utc = new DateTime(2026, 11, 22, 12, 0, 0, DateTimeKind.Utc);
        Assert.Equal(new DateTime(2026, 11, 23, 2, 0, 0), SyncSchedule.NextRunUtc(utc, TwoAm, TimeZoneInfo.Utc));
        Assert.Equal(new DateTime(2026, 11, 22, 23, 0, 0), SyncSchedule.NextRunUtc(utc, TwoAm, Istanbul));
    }
}

public class SyncNotificationRulesTests
{
    [Fact]
    public void Failure_text_has_no_error_details_and_counts_repeats()
    {
        var first = NotificationTexts.SyncFailed(new DateTime(2026, 11, 23, 2, 0, 0), 1);
        Assert.Equal(new NotificationText(NotificationType.SyncFailed, "OBİS senkronizasyonu başarısız",
            "Mevcut veri korundu · 23 Kas 2026, 02:00", "/senkronizasyon"), first);

        var third = NotificationTexts.SyncFailed(new DateTime(2026, 11, 25, 2, 0, 0), 3);
        Assert.Equal("3 çalışma üst üste başarısız · son: 25 Kas 2026, 02:00 · mevcut veri korundu", third.Body);
    }

    [Theory]
    [InlineData(null, 0)]
    [InlineData("", 0)]
    [InlineData("abc", 0)]
    [InlineData("-2", 0)]
    [InlineData("4", 4)]
    public void Failure_count_is_parsed_safely(string? payload, int expected) =>
        Assert.Equal(expected, NotificationRules.ParseFailureCount(payload));

    [Fact]
    public void Retention_cutoff_is_days_before_now()
    {
        var now = new DateTime(2026, 11, 22, 0, 0, 0, DateTimeKind.Utc);
        Assert.Equal(new DateTime(2026, 8, 24, 0, 0, 0, DateTimeKind.Utc), NotificationRules.RetentionCutoff(now, 90));
    }
}
