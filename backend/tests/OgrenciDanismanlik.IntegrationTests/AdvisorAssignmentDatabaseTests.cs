using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;
using OgrenciDanismanlik.Infrastructure.Persistence;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>"Bir öğrencinin aynı anda tek aktif danışmanı olur" kuralının veritabanında korunduğunu doğrular.</summary>
[Collection(DatabaseCollection.Name)]
public class AdvisorAssignmentDatabaseTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    public Task InitializeAsync() => fixture.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Second_active_assignment_for_same_student_is_rejected()
    {
        await using var db = fixture.CreateContext();
        var (student, advisor1, advisor2) = await SeedAsync(db, "A");

        db.AdvisorAssignments.Add(NewAssignment(student, advisor1, endDate: null));
        await db.SaveChangesAsync();

        db.AdvisorAssignments.Add(NewAssignment(student, advisor2, endDate: null));

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task New_assignment_is_allowed_after_previous_one_is_closed()
    {
        await using var db = fixture.CreateContext();
        var (student, advisor1, advisor2) = await SeedAsync(db, "B");

        var old = NewAssignment(student, advisor1, endDate: null);
        db.AdvisorAssignments.Add(old);
        await db.SaveChangesAsync();

        // Danışman değişikliği: eski atama silinmez, kapatılır
        old.EndDate = new DateOnly(2026, 2, 1);
        db.AdvisorAssignments.Add(NewAssignment(student, advisor2, endDate: null));
        await db.SaveChangesAsync();

        var history = await db.AdvisorAssignments.Where(a => a.StudentId == student.Id).ToListAsync();
        Assert.Equal(2, history.Count);
        Assert.Single(history, a => a.EndDate == null);
    }

    private static AdvisorAssignment NewAssignment(Student student, Advisor advisor, DateOnly? endDate) => new()
    {
        Student = student,
        Advisor = advisor,
        StartDate = new DateOnly(2025, 9, 15),
        EndDate = endDate,
        Source = AssignmentSource.Manual
    };

    /// <summary>Her test kendi bölümünü/öğrencisini oluşturur; benzersiz alanlar çakışmasın diye önek kullanılır.</summary>
    private static async Task<(Student, Advisor, Advisor)> SeedAsync(AppDbContext db, string prefix)
    {
        var department = new Department { Code = $"T{prefix}", Name = "Test Bölümü", FacultyName = "Test Fakültesi" };
        var student = new Student
        {
            StudentNumber = $"{prefix}0000001", FirstName = "Test", LastName = "Öğrenci", Department = department,
            ClassYear = 2, Status = StudentStatus.Active, Email = $"{prefix}ogr@test.local",
            EnrolledOn = new DateOnly(2024, 9, 15), Gpa = 2.50m, TotalEcts = 60, LastSyncedAt = DateTime.UtcNow
        };
        var advisor1 = NewAdvisor(department, $"{prefix}-1");
        var advisor2 = NewAdvisor(department, $"{prefix}-2");

        db.AddRange(student, advisor1, advisor2);
        await db.SaveChangesAsync();
        return (student, advisor1, advisor2);
    }

    private static Advisor NewAdvisor(Department department, string code) => new()
    {
        StaffCode = code, Title = "Dr. Öğr. Üyesi", FirstName = "Test", LastName = $"Danışman {code}",
        Department = department, Email = $"{code}@test.local", LastSyncedAt = DateTime.UtcNow
    };
}
