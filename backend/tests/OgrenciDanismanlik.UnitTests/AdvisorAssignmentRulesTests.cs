using OgrenciDanismanlik.Application.AdvisorAssignments;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.UnitTests;

/// <summary>Danışman atama iş kuralları (rapor F11, Bölüm 11: aynı anda tek aktif atama).</summary>
public class AdvisorAssignmentRulesTests
{
    private static readonly DateOnly Today = new(2026, 11, 20);

    [Fact]
    public void Student_without_advisor_gets_new_assignment()
    {
        Assert.Equal(AssignmentDecision.Assign, AdvisorAssignmentRules.Decide(currentAdvisorId: null, targetAdvisorId: 5));
    }

    [Fact]
    public void Student_with_other_advisor_is_reassigned()
    {
        Assert.Equal(AssignmentDecision.Reassign, AdvisorAssignmentRules.Decide(currentAdvisorId: 3, targetAdvisorId: 5));
    }

    [Fact]
    public void Same_advisor_is_left_unchanged()
    {
        Assert.Equal(AssignmentDecision.Unchanged, AdvisorAssignmentRules.Decide(currentAdvisorId: 5, targetAdvisorId: 5));
    }

    [Fact]
    public void Change_date_is_today_normally()
    {
        Assert.Equal(Today, AdvisorAssignmentRules.ChangeDate(new DateOnly(2024, 9, 1), Today));
        Assert.Equal(Today, AdvisorAssignmentRules.ChangeDate(null, Today));
    }

    [Fact]
    public void Change_date_never_precedes_current_start()
    {
        // OBİS ileri tarihli bir atama gönderdiyse kapanış tarihi başlangıçtan önce olamaz (veritabanı check constraint'i)
        var futureStart = Today.AddDays(10);
        Assert.Equal(futureStart, AdvisorAssignmentRules.ChangeDate(futureStart, Today));
    }

    [Theory]
    [InlineData(true, StudentStatus.Active, true)]
    [InlineData(true, StudentStatus.Frozen, true)]        // kaydını donduran öğrenci döndüğünde danışmana ihtiyaç duyar
    [InlineData(true, StudentStatus.Graduated, false)]
    [InlineData(true, StudentStatus.Withdrawn, false)]
    [InlineData(false, StudentStatus.Active, false)]      // OBİS'ten artık gelmeyen (pasif) kayıt
    public void Only_active_or_frozen_students_are_assignable(bool isActive, StudentStatus status, bool expected)
    {
        Assert.Equal(expected, AdvisorAssignmentRules.IsStudentAssignable(isActive, status));
    }

    [Fact]
    public void Valid_request_passes()
    {
        Assert.Null(AdvisorAssignmentRules.ValidateRequest(new AssignAdvisorRequest([1, 2, 3], 7, "Danışman izinde")));
    }

    [Fact]
    public void Empty_student_list_is_rejected()
    {
        Assert.Equal("En az bir öğrenci seçmelisiniz.", AdvisorAssignmentRules.ValidateRequest(new AssignAdvisorRequest([], 7, null)));
    }

    [Fact]
    public void Batch_size_is_limited()
    {
        var ids = Enumerable.Range(1, AdvisorAssignmentRules.MaxBatchSize).ToList();
        Assert.Null(AdvisorAssignmentRules.ValidateRequest(new AssignAdvisorRequest(ids, 7, null)));

        ids.Add(AdvisorAssignmentRules.MaxBatchSize + 1);
        Assert.Contains("en fazla", AdvisorAssignmentRules.ValidateRequest(new AssignAdvisorRequest(ids, 7, null)));
    }

    [Fact]
    public void Duplicate_students_are_rejected()
    {
        Assert.Contains("birden fazla", AdvisorAssignmentRules.ValidateRequest(new AssignAdvisorRequest([1, 2, 1], 7, null)));
    }

    [Fact]
    public void Note_length_is_limited_after_trimming()
    {
        var max = new string('a', AdvisorAssignmentRules.NoteMaxLength);
        Assert.Null(AdvisorAssignmentRules.ValidateRequest(new AssignAdvisorRequest([1], 7, $"  {max}  ")));
        Assert.NotNull(AdvisorAssignmentRules.ValidateRequest(new AssignAdvisorRequest([1], 7, max + "a")));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("   ", null)]
    [InlineData("  Danışman izinde  ", "Danışman izinde")]
    public void Note_is_normalized(string? input, string? expected)
    {
        Assert.Equal(expected, AdvisorAssignmentRules.NormalizeNote(input));
    }
}
