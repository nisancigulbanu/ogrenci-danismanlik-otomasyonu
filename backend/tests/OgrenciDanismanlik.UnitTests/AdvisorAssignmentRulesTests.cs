using OgrenciDanismanlik.Application.AdvisorAssignments;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.UnitTests;

/// <summary>
/// Danışman ataması kuralları. Atamalar yalnızca OBİS'ten gelir (6.2); "aynı anda tek aktif atama" kuralı senkronizasyonda
/// ve veritabanı index'inde sınanır (ObisSyncServiceTests, AdvisorAssignmentDatabaseTests).
/// </summary>
public class AdvisorAssignmentRulesTests
{
    [Theory]
    [InlineData(StudentStatus.Active, true)]
    [InlineData(StudentStatus.Frozen, true)]                    // kaydını donduran öğrenci döndüğünde danışmana ihtiyaç duyar
    [InlineData(StudentStatus.Erasmus, true)]
    [InlineData(StudentStatus.DisciplinarySuspension, true)]
    [InlineData(StudentStatus.Graduated, false)]
    [InlineData(StudentStatus.Withdrawn, false)]
    [InlineData(StudentStatus.TransferredOut, false)]
    public void Only_enrolled_students_keep_an_active_assignment(StudentStatus status, bool expected)
    {
        Assert.Equal(expected, AdvisorAssignmentRules.IsEnrolledStatus(status));
    }
}
