using OgrenciDanismanlik.Application.Alerts;
using OgrenciDanismanlik.Application.Curricula;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.UnitTests;

/// <summary>Müfredat ve eksik ders kuralları (rapor F8).</summary>
public class CurriculumRulesTests
{
    private const int PastTerm = 1;
    private const int CurrentTerm = 2;

    private static readonly CurriculumCourseInfo[] Curriculum =
    [
        new("MAT101", "Matematik I", 6, 1, true),
        new("BM203", "Sayısal Tasarım", 6, 3, true),
        new("BM305", "Veritabanı Yönetim Sistemleri", 6, 5, true),
        new("BM307", "İşletim Sistemleri", 6, 5, true),
        new("BMS21", "Mobil Programlama (seçmeli)", 3, 5, false),
        new("BM401", "Bitirme Projesi I", 6, 7, true),
    ];

    [Theory]
    [InlineData(1, TermSeason.Fall, 1)]
    [InlineData(1, TermSeason.Spring, 2)]
    [InlineData(3, TermSeason.Fall, 5)]
    [InlineData(3, TermSeason.Spring, 6)]
    [InlineData(3, TermSeason.Summer, 6)]       // yaz, bahar yarıyılının sonu sayılır
    public void Current_semester_comes_from_class_year_and_season(int classYear, TermSeason season, int expected)
    {
        Assert.Equal(expected, CurriculumRules.CurrentSemester(classYear, season));
    }

    [Fact]
    public void Passed_courses_are_not_missing_even_if_failed_before()
    {
        var records = new[]
        {
            new StudentCourseRecord("MAT101", PastTerm - 1, EnrollmentStatus.Failed),
            new StudentCourseRecord("MAT101", PastTerm, EnrollmentStatus.Passed),       // tekrar alıp geçti
            new StudentCourseRecord("BM203", PastTerm, EnrollmentStatus.Passed),
            new StudentCourseRecord("BM305", PastTerm, EnrollmentStatus.Passed),
            new StudentCourseRecord("BM307", PastTerm, EnrollmentStatus.Passed),
            new StudentCourseRecord("BM401", PastTerm, EnrollmentStatus.Passed),
        };

        Assert.Empty(Find(records, semester: 7));
    }

    [Fact]
    public void Course_passed_earlier_stays_passed_when_a_later_attempt_failed()
    {
        // Yalnızca en son kayda bakılsaydı ders yanlışlıkla eksik görünürdü (not yükseltmek için tekrar alınmış olabilir)
        var records = new[]
        {
            new StudentCourseRecord("MAT101", PastTerm - 1, EnrollmentStatus.Passed),
            new StudentCourseRecord("MAT101", PastTerm, EnrollmentStatus.Failed),
        };

        Assert.DoesNotContain(Find(records, semester: 5), m => m.Code == "MAT101");
    }

    [Fact]
    public void Codes_are_compared_case_insensitively()
    {
        var records = new[] { new StudentCourseRecord("mat101", PastTerm, EnrollmentStatus.Passed) };

        Assert.DoesNotContain(Find(records, semester: 5), m => m.Code == "MAT101");
    }

    [Fact]
    public void Missing_courses_have_status_overdue_and_offered_flags()
    {
        var records = new[]
        {
            new StudentCourseRecord("MAT101", PastTerm, EnrollmentStatus.Failed),       // kaldı, bu dönem almıyor
            new StudentCourseRecord("BM305", CurrentTerm, EnrollmentStatus.Enrolled),   // bu dönem alıyor
        };

        var missing = Find(records, semester: 5, offered: ["MAT101", "BM305", "BM307"]);

        Assert.Equal(["MAT101", "BM203", "BM305", "BM307", "BM401"], missing.Select(m => m.Code));   // seçmeli yok, yarıyıl sırası
        Assert.Equal(new MissingCourse("MAT101", "Matematik I", 6, 1, MissingCourseStatus.Failed, IsOverdue: true, IsOfferedThisTerm: true), missing[0]);
        Assert.Equal((MissingCourseStatus.NotTaken, true, false), (missing[1].Status, missing[1].IsOverdue, missing[1].IsOfferedThisTerm));
        Assert.Equal((MissingCourseStatus.EnrolledNow, false), (missing[2].Status, missing[2].IsOverdue));   // aynı yarıyıl geride değil
        Assert.False(missing[4].IsOverdue);                                                                 // ileriki yarıyıl
    }

    [Fact]
    public void Alert_counts_only_overdue_offered_and_not_enrolled_courses()
    {
        var records = new[]
        {
            new StudentCourseRecord("MAT101", PastTerm, EnrollmentStatus.Failed),       // sayılır: geride, açık, almıyor
            new StudentCourseRecord("BM203", PastTerm, EnrollmentStatus.Failed),
            new StudentCourseRecord("BM203", CurrentTerm, EnrollmentStatus.Enrolled),   // sayılmaz: bu dönem alıyor
        };

        // BM307 açık ama geride değil; BM401 ileride; BM203 alıyor; açılmamış ders sayılmaz
        var missing = Find(records, semester: 5, offered: ["MAT101", "BM203", "BM307", "BM401"]);
        Assert.Equal(1, CurriculumRules.CountForAlert(missing));

        // Dönem başı: henüz kayıt yok, hiçbir ders açık değil → uyarı yok
        Assert.Equal(0, CurriculumRules.CountForAlert(Find(records, semester: 5, offered: [])));
    }

    [Theory]
    [InlineData(TermSeason.Fall, true)]
    [InlineData(TermSeason.Spring, true)]
    [InlineData(TermSeason.Summer, false)]      // yaz isteğe bağlı: eksik ders uyarısı değerlendirilmez
    public void Missing_courses_are_evaluated_only_in_fall_and_spring(TermSeason season, bool expected)
    {
        Assert.Equal(expected, CurriculumRules.EvaluatesMissingCourses(season));
    }

    [Fact]
    public void In_summer_missing_course_alerts_are_neither_opened_nor_closed_but_other_alerts_are()
    {
        var springMissing = new Alert { StudentId = 1, Type = AlertType.MissingMandatoryCourses, TermId = PastTerm };
        var springGpa = new Alert { StudentId = 1, Type = AlertType.LowGpa, TermId = PastTerm };
        // Yaz okulundaki kayıtlar başka bir öğrenci için yeni eksik ders koşulu oluştursa bile...
        var summerTriggered = new HashSet<AlertKey> { new(2, AlertType.MissingMandatoryCourses, CurrentTerm, null) };

        var scoped = AlertRules.ReconcilableAlerts([springMissing, springGpa], TermSeason.Summer).ToList();
        var plan = AlertRules.Reconcile(scoped, summerTriggered.Where(k => k.Type != AlertType.MissingMandatoryCourses).ToHashSet());

        Assert.DoesNotContain(springMissing, plan.ToResolve);   // bahardan kalan eksik ders uyarısı açık kalır
        Assert.Contains(springGpa, plan.ToResolve);             // diğer türler yazın da değerlendirilir
        Assert.Empty(plan.ToCreate);

        // Güzde aynı uyarı yeniden değerlendirilir (önceki dönemin uyarısı kapanır)
        var fallPlan = AlertRules.Reconcile(AlertRules.ReconcilableAlerts([springMissing], TermSeason.Fall), new HashSet<AlertKey>());
        Assert.Contains(springMissing, fallPlan.ToResolve);
    }

    [Theory]
    [InlineData("Lisans Programı", 240, true)]
    [InlineData("  ", 240, false)]
    [InlineData("Lisans Programı", 0, false)]
    [InlineData("Lisans Programı", 401, false)]
    public void Curriculum_name_and_graduation_ects_are_validated(string name, int ects, bool valid)
    {
        Assert.Equal(valid, CurriculumRules.Validate(name, ects) is null);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(12, true)]
    [InlineData(13, false)]
    public void Semester_is_validated(int semester, bool valid)
    {
        Assert.Equal(valid, CurriculumRules.ValidateSemester(semester) is null);
    }

    private static IReadOnlyList<MissingCourse> Find(StudentCourseRecord[] records, int semester, string[]? offered = null) =>
        CurriculumRules.FindMissingMandatory(Curriculum, records, CurrentTerm, semester,
            (offered ?? []).ToHashSet(StringComparer.OrdinalIgnoreCase));
}
