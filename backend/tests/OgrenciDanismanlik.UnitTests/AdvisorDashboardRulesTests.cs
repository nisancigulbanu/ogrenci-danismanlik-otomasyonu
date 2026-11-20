using OgrenciDanismanlik.Application.Dashboard;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.UnitTests;

/// <summary>Danışman paneli: dikkat listesi sırası, ana rozet seçimi ve gecikmiş görüşmeler.</summary>
public class AdvisorDashboardRulesTests
{
    private static readonly DateOnly Today = new(2026, 11, 20);

    [Fact]
    public void Students_with_undiscussed_alerts_come_first()
    {
        var discussedOnly = Student("Ak", lastMeeting: null, Group(AlertType.LowGpa, count: 1, undiscussed: 0));
        var followUpOnly = Student("Bal", lastMeeting: null);
        var undiscussed = Student("Can", lastMeeting: Today, Group(AlertType.CourseRepeat, count: 1, undiscussed: 1));

        var ordered = AdvisorDashboardRules.OrderAttention([discussedOnly, followUpOnly, undiscussed]);

        Assert.Equal(["Can", "Ak", "Bal"], ordered.Select(s => s.LastName));
    }

    [Fact]
    public void More_undiscussed_alerts_come_first()
    {
        var one = Student("Ak", lastMeeting: null, Group(AlertType.LowGpa, 1, 1));
        var three = Student("Bal", lastMeeting: Today, Group(AlertType.LowGpa, 1, 1), Group(AlertType.AbsenceNearLimit, 2, 2));

        Assert.Equal(["Bal", "Ak"], AdvisorDashboardRules.OrderAttention([one, three]).Select(s => s.LastName));
    }

    [Fact]
    public void Longest_without_meeting_comes_first_and_never_met_is_first()
    {
        var recent = Student("Ak", Today.AddDays(-2), Group(AlertType.LowGpa, 1, 1));
        var old = Student("Bal", Today.AddDays(-40), Group(AlertType.LowGpa, 1, 1));
        var never = Student("Can", null, Group(AlertType.LowGpa, 1, 1));

        Assert.Equal(["Can", "Bal", "Ak"], AdvisorDashboardRules.OrderAttention([recent, old, never]).Select(s => s.LastName));
    }

    [Fact]
    public void Ties_are_ordered_by_turkish_last_name()
    {
        var students = new[] { "Şahin", "Çelik", "Arslan", "Zengin" }.Select(name => Student(name, null)).ToList();

        Assert.Equal(["Arslan", "Çelik", "Şahin", "Zengin"], AdvisorDashboardRules.OrderAttention(students).Select(s => s.LastName));
    }

    [Fact]
    public void Primary_badge_prefers_undiscussed_then_type_priority()
    {
        var groups = new[]
        {
            Group(AlertType.MissingMandatoryCourses, 1, 1),
            Group(AlertType.LowGpa, 1, 0),                 // görüşülmüş: geride kalır
            Group(AlertType.CourseRepeat, 1, 1),
            Group(AlertType.AbsenceNearLimit, 2, 1),
        };

        Assert.Equal(
            [AlertType.AbsenceNearLimit, AlertType.CourseRepeat, AlertType.MissingMandatoryCourses, AlertType.LowGpa],
            AdvisorDashboardRules.OrderAlertGroups(groups).Select(g => g.Type));
    }

    [Theory]
    [InlineData(-1, true)]
    [InlineData(0, false)]      // bugün planlanan görüşme henüz gecikmiş değil
    [InlineData(3, false)]
    public void Planned_meeting_is_overdue_only_before_today(int offsetDays, bool expected)
    {
        Assert.Equal(expected, AdvisorDashboardRules.IsOverdue(Today.AddDays(offsetDays), Today));
    }

    [Fact]
    public void Planned_meetings_are_ordered_by_date_so_overdue_come_first()
    {
        var meetings = new[] { Today.AddDays(4), Today.AddDays(-7), Today, Today.AddDays(-1) }
            .Select((date, i) => new PlannedMeeting(i, $"{i}", "Ad", $"Soyad{i}", date, date < Today, MeetingTopic.Other))
            .ToList();

        var ordered = AdvisorDashboardRules.OrderPlanned(meetings);

        Assert.Equal([Today.AddDays(-7), Today.AddDays(-1), Today, Today.AddDays(4)], ordered.Select(m => m.NextMeetingDate));
        Assert.Equal([true, true, false, false], ordered.Select(m => m.IsOverdue));
    }

    private static DashboardAlertGroup Group(AlertType type, int count, int undiscussed) =>
        new(type, count, undiscussed, Gpa: null, MaxAttempt: null, MissingCount: null);

    private static DashboardStudent Student(string lastName, DateOnly? lastMeeting, params DashboardAlertGroup[] alerts) =>
        new(lastName.Length, "000", "Test", lastName, 2, lastMeeting, RequiresFollowUp: alerts.Length == 0, alerts);
}
