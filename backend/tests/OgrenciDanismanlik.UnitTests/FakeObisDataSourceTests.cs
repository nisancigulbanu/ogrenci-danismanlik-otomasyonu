using System.Text.Json;
using OgrenciDanismanlik.Application.Curricula;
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
        Assert.Contains(snapshot.Enrollments, e => e.AttemptNumber >= 2);
        Assert.Contains(snapshot.Enrollments,
            e => e.Status == EnrollmentStatus.Enrolled && e.AbsenceCount == e.AbsenceLimit - 1);
    }

    [Fact]
    public void Data_is_consistent()
    {
        var snapshot = FakeObisDataSource.Generate(Today);
        var studentNumbers = snapshot.Students.Select(s => s.StudentNumber).ToHashSet();
        var courseCodes = snapshot.Courses.Select(c => c.Code).ToHashSet();
        var terms = snapshot.Terms.Select(t => (t.AcademicYear, t.Season)).ToHashSet();

        Assert.Equal(snapshot.Students.Count, studentNumbers.Count);              // öğrenci no benzersiz
        Assert.InRange(snapshot.Students.Count, 150, 250);
        Assert.Equal(240, snapshot.Courses.Sum(c => c.Ects));                     // müfredat toplamı 240 AKTS
        Assert.All(snapshot.Enrollments, e =>
        {
            Assert.Contains(e.StudentNumber, studentNumbers);
            Assert.Contains(e.CourseCode, courseCodes);
            Assert.Contains((e.AcademicYear, e.Season), terms);
        });
        Assert.All(snapshot.Students, s =>
        {
            // Mezunların ve okuldan ayrılanların aktif danışmanı olmaz; diğerlerinin en fazla bir danışmanı vardır
            var assignmentCount = snapshot.AdvisorAssignments.Count(a => a.StudentNumber == s.StudentNumber);
            Assert.InRange(assignmentCount, 0, FakeObisDataSource.HasAdvisor(s.Status) ? 1 : 0);
            Assert.InRange(s.Gpa ?? 0m, 0m, 4m);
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
    public void Students_away_from_school_have_no_current_term_enrollments()
    {
        var snapshot = FakeObisDataSource.Generate(Today);
        var away = snapshot.Students
            .Where(s => s.Status is not (StudentStatus.Active or StudentStatus.Graduated))
            .Select(s => s.StudentNumber).ToHashSet();

        Assert.NotEmpty(away);
        Assert.DoesNotContain(snapshot.Enrollments, e => away.Contains(e.StudentNumber) && e.Status == EnrollmentStatus.Enrolled);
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

    [Fact]
    public void Every_course_planned_for_the_current_season_has_enrollments_so_it_counts_as_offered()
    {
        var snapshot = FakeObisDataSource.Generate(Today);
        var current = snapshot.Terms.OrderBy(t => t.StartDate).Last();
        var parity = current.Season == TermSeason.Fall ? 1 : 0;
        var enrolledCodes = snapshot.Enrollments
            .Where(e => e.AcademicYear == current.AcademicYear && e.Season == current.Season)
            .Select(e => e.CourseCode).ToHashSet();

        // "Açılan ders" = güncel dönemde en az bir kaydı olan ders (IOfferedCourses); demo verisi bunu sağlamalı
        Assert.All(FakeCurriculum.Courses.Where(c => c.Semester % 2 == parity), c => Assert.Contains(c.Code, enrolledCodes));
    }

    [Fact]
    public void Some_students_have_overdue_offered_mandatory_courses_they_are_not_taking()
    {
        var snapshot = FakeObisDataSource.Generate(Today);
        var current = snapshot.Terms.OrderBy(t => t.StartDate).Last();
        var termIds = snapshot.Terms.Select((t, i) => (t, i)).ToDictionary(x => (x.t.AcademicYear, x.t.Season), x => x.i);
        var currentId = termIds[(current.AcademicYear, current.Season)];
        var offered = snapshot.Enrollments
            .Where(e => termIds[(e.AcademicYear, e.Season)] == currentId)
            .Select(e => e.CourseCode).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var curriculum = FakeCurriculum.Courses
            .Select(c => new CurriculumCourseInfo(c.Code, c.Name, c.Ects, c.Semester, !c.Code.StartsWith("BMS"))).ToList();
        var records = snapshot.Enrollments.ToLookup(e => e.StudentNumber,
            e => new StudentCourseRecord(e.CourseCode, termIds[(e.AcademicYear, e.Season)], e.Status));

        // Eksik ders uyarısı demoda görünsün: kaldığı dersi bu dönem tekrar almayan öğrenciler (tek karşılaştırma noktasıyla)
        var withAlert = snapshot.Students
            .Where(s => s.Status == StudentStatus.Active)
            .Count(s => CurriculumRules.CountForAlert(CurriculumRules.FindMissingMandatory(curriculum, records[s.StudentNumber],
                currentId, CurriculumRules.CurrentSemester(s.ClassYear, current.Season), offered)) > 0);
        Assert.InRange(withAlert, 1, snapshot.Students.Count / 4);
    }
}
