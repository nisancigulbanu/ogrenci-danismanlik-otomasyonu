using System.Text.Json;
using OgrenciDanismanlik.Domain.Enums;
using OgrenciDanismanlik.Infrastructure.Obis.Fake;

namespace OgrenciDanismanlik.UnitTests;

public class FakeObisDataSourceTests
{
    private static readonly DateOnly Today = new(2026, 11, 17);

    [Fact]
    public void Generates_identical_data_for_same_day()
    {
        var first = JsonSerializer.Serialize(FakeObisDataSource.Generate(Today));
        var second = JsonSerializer.Serialize(FakeObisDataSource.Generate(Today));

        Assert.Equal(first, second);
    }

    [Fact]
    public void Contains_fixed_design_users()
    {
        var snapshot = FakeObisDataSource.Generate(Today);

        var advisor = Assert.Single(snapshot.Advisors, a => a.StaffCode == FakeObisDataSource.FixedAdvisorStaffCode);
        Assert.Equal(("Ayşe", "Kaya"), (advisor.FirstName, advisor.LastName));

        var student = Assert.Single(snapshot.Students, s => s.StudentNumber == FakeObisDataSource.FixedStudentNumber);
        Assert.Equal(("Mehmet", "Yılmaz"), (student.FirstName, student.LastName));
        Assert.True(student.Gpa < 2.00m);
        Assert.Contains(snapshot.AdvisorAssignments,
            a => a.StudentNumber == student.StudentNumber && a.StaffCode == advisor.StaffCode);
    }

    [Fact]
    public void Contains_risk_cases_for_alert_screens()
    {
        var snapshot = FakeObisDataSource.Generate(Today);

        Assert.Contains(snapshot.Students, s => s.Gpa < 2.00m);
        Assert.Contains(snapshot.Students, s => s.Status == StudentStatus.Graduated);   // tüm dersleri geçenler mezun
    }

    [Fact]
    public void Data_is_consistent()
    {
        var snapshot = FakeObisDataSource.Generate(Today);
        var studentNumbers = snapshot.Students.Select(s => s.StudentNumber).ToHashSet();
        var terms = snapshot.Terms.Select(t => (t.AcademicYear, t.Season)).ToHashSet();

        Assert.Equal(snapshot.Students.Count, studentNumbers.Count);              // öğrenci no benzersiz
        Assert.InRange(snapshot.Students.Count, 150, 250);
        Assert.All(snapshot.TermResults, r =>
        {
            Assert.Contains(r.StudentNumber, studentNumbers);
            Assert.Contains((r.AcademicYear, r.Season), terms);
            Assert.InRange(r.TermGpa, 0m, 4m);
        });
        Assert.All(snapshot.Students, s =>
        {
            // En fazla bir danışman satırı. Mezunların ve okuldan ayrılanların aktif danışmanı olmaz: son danışmanları
            // kapalı dönem (EndDate dolu) olarak gelir (Arşiv, Salı revizyonu madde 2)
            var rows = snapshot.AdvisorAssignments.Where(a => a.StudentNumber == s.StudentNumber).ToList();
            Assert.InRange(rows.Count, 0, 1);
            if (FakeObisDataSource.HasAdvisor(s.Status))
            {
                Assert.All(rows, a => Assert.Null(a.EndDate));
            }
            else
            {
                Assert.NotNull(Assert.Single(rows).EndDate);
            }
            Assert.InRange(s.Gpa ?? 0m, 0m, 4m);
            Assert.InRange(s.TotalEcts, 0, 240);                                   // iç ders planı toplamı 240 AKTS
            Assert.InRange(s.CurrentTermEcts, 0, 90);                              // tekrar alınan derslerle 30'u aşabilir
            Assert.Equal($"{s.StudentNumber}@ogr.selcuk.edu.tr", s.Email);
            Assert.Equal(FakeObisDataSource.DepartmentCode, s.DepartmentCode);
        });
    }

    [Fact]
    public void Department_uses_six_digit_code_and_has_a_head_from_its_advisors()
    {
        var snapshot = FakeObisDataSource.Generate(Today);

        var department = Assert.Single(snapshot.Departments);
        Assert.Equal("331100", department.Code);
        var head = Assert.Single(snapshot.Advisors, a => a.StaffCode == department.HeadStaffCode);
        Assert.Equal(department.Code, head.DepartmentCode);
        Assert.All(snapshot.Advisors, a => Assert.EndsWith("@selcuk.edu.tr", a.Email));
    }

    [Fact]
    public void Every_student_status_and_academic_flag_has_examples()
    {
        var snapshot = FakeObisDataSource.Generate(Today);

        // Duruma göre listeleme ekranında her durumdan örnek görünsün
        Assert.All(Enum.GetValues<StudentStatus>(), status => Assert.Contains(snapshot.Students, s => s.Status == status));
        Assert.Contains(snapshot.Students, s => s.EducationType == EducationType.Evening);
        Assert.Contains(snapshot.Students, s => s.CanGraduate && s.Status == StudentStatus.Active);
        Assert.Contains(snapshot.Students, s => s.HasDisciplinaryPenalty && s.Status == StudentStatus.Active);
        Assert.Contains(snapshot.Students, s => s.ExceedsNormalDuration);

        // Mezun olmuş öğrenci "mezun olabilir" işareti taşımaz; uzaklaştırma alan öğrencinin disiplin cezası işareti vardır
        Assert.DoesNotContain(snapshot.Students, s => s.Status == StudentStatus.Graduated && s.CanGraduate);
        Assert.All(snapshot.Students.Where(s => s.Status == StudentStatus.DisciplinarySuspension), s => Assert.True(s.HasDisciplinaryPenalty));
    }

    [Fact]
    public void Only_students_at_school_have_current_term_ects()
    {
        var snapshot = FakeObisDataSource.Generate(Today);
        var away = snapshot.Students.Where(s => s.Status is not (StudentStatus.Active or StudentStatus.Graduated)).ToList();

        Assert.NotEmpty(away);
        Assert.All(away, s => Assert.Equal(0, s.CurrentTermEcts));
        Assert.True(snapshot.Students.Single(s => s.StudentNumber == FakeObisDataSource.FixedStudentNumber).CurrentTermEcts > 0);
        Assert.True(snapshot.Students.Count(s => s.Status == StudentStatus.Active && s.CurrentTermEcts > 0) > 100);
    }

    [Fact]
    public void Some_new_first_year_students_have_no_advisor_yet()
    {
        var snapshot = FakeObisDataSource.Generate(Today);
        var assigned = snapshot.AdvisorAssignments.Select(a => a.StudentNumber).ToHashSet();

        // Senaryo 5: danışmanı atanmamış yeni kayıtlar atama ekranında listelenir
        var unassigned = snapshot.Students.Where(s => FakeObisDataSource.HasAdvisor(s.Status) && !assigned.Contains(s.StudentNumber)).ToList();
        Assert.Equal(FakeObisDataSource.UnassignedNewStudents, unassigned.Count);
        Assert.All(unassigned, s => Assert.Equal(1, s.ClassYear));
    }
}
