using OgrenciDanismanlik.Application.AdvisorAssignments;
using OgrenciDanismanlik.Application.Students;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.UnitTests;

/// <summary>Arşiv kuralı (Salı revizyonu, madde 2): bölümle kaydı biten ya da OBİS'ten kalkan öğrenci arşivdedir.</summary>
public class StudentArchiveRulesTests
{
    [Theory]
    [MemberData(nameof(AllStatuses))]
    public void Archive_matches_the_statuses_whose_assignment_is_closed_in_sync(StudentStatus status)
    {
        // Senkronizasyon kaydı biten öğrencinin danışmanlığını kapatır; arşiv aynı statüleri kullanmalı
        Assert.Equal(!AdvisorAssignmentRules.IsEnrolledStatus(status), StudentArchiveRules.IsArchivedStudent(Student(status, isActive: true)));
        Assert.Equal(!StudentArchiveRules.IsArchivedStudent(Student(status, isActive: true)),
            StudentArchiveRules.IsNotArchived.Compile()(Student(status, isActive: true)));
    }

    [Theory]
    [MemberData(nameof(AllStatuses))]
    public void Student_removed_from_obis_is_archived(StudentStatus status)
    {
        Assert.True(StudentArchiveRules.IsArchivedStudent(Student(status, isActive: false)));
        Assert.False(StudentArchiveRules.IsNotArchived.Compile()(Student(status, isActive: false)));
    }

    public static TheoryData<StudentStatus> AllStatuses() => new(Enum.GetValues<StudentStatus>());

    private static Student Student(StudentStatus status, bool isActive) => new()
    {
        StudentNumber = "1", FirstName = "A", LastName = "B", Email = "a@b", Status = status, IsActive = isActive
    };
}
