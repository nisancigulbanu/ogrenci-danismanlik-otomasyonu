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
            // Mezunların aktif danışmanı olmaz; diğerlerinin en fazla bir danışmanı vardır
            var assignmentCount = snapshot.AdvisorAssignments.Count(a => a.StudentNumber == s.StudentNumber);
            Assert.InRange(assignmentCount, 0, s.Status == StudentStatus.Graduated ? 0 : 1);
            Assert.InRange(s.Gpa ?? 0m, 0m, 4m);
            Assert.EndsWith("@ogr.ornek.edu.tr", s.Email);
        });
    }

    [Fact]
    public void Some_new_first_year_students_have_no_advisor_yet()
    {
        var snapshot = FakeObisDataSource.Generate(Today);
        var assigned = snapshot.AdvisorAssignments.Select(a => a.StudentNumber).ToHashSet();

        // Senaryo 5: danışmanı atanmamış yeni kayıtlar atama ekranında listelenir
        var unassigned = snapshot.Students.Where(s => s.Status != StudentStatus.Graduated && !assigned.Contains(s.StudentNumber)).ToList();
        Assert.Equal(FakeObisDataSource.UnassignedNewStudents, unassigned.Count);
        Assert.All(unassigned, s => Assert.Equal(1, s.ClassYear));
    }
}
