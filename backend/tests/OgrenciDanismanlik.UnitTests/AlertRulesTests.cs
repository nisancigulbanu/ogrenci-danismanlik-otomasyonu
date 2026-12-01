using OgrenciDanismanlik.Application.Alerts;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.UnitTests;

/// <summary>Uyarı kuralları (rapor F7). Ders verisi kapsam dışı olduğundan (5.9) tek kural GANO eşiğidir.</summary>
public class AlertRulesTests
{
    private static readonly DateTime Now = new(2026, 11, 20, 3, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Earlier = Now.AddDays(-10);

    [Theory]
    [InlineData(1.99, true)]
    [InlineData(2.00, false)]     // eşik dahil değil: "2.00 altı"
    [InlineData(3.10, false)]
    public void Low_gpa_is_strictly_below_threshold(double gpa, bool expected)
    {
        Assert.Equal(expected, AlertRules.IsLowGpa((decimal)gpa, 2.00m));
    }

    [Fact]
    public void Student_without_gpa_gets_no_gpa_alert()
    {
        Assert.False(AlertRules.IsLowGpa(null, 2.00m));
    }

    [Fact]
    public void New_condition_creates_alert()
    {
        var key = new AlertKey(1, AlertType.LowGpa, 10);

        var plan = AlertRules.Reconcile([], new HashSet<AlertKey> { key });
        var created = AlertRules.Apply(plan, Now);

        var alert = Assert.Single(created);
        Assert.Equal(key, AlertRules.Key(alert));
        Assert.Equal(Now, alert.CreatedAt);
        Assert.Empty(plan.ToReopen);
        Assert.Empty(plan.ToResolve);
    }

    [Fact]
    public void Continuing_condition_keeps_alert_and_its_discussed_state()
    {
        var discussed = Alert(1, AlertType.LowGpa, discussedAt: Earlier, noteId: 99);

        var plan = AlertRules.Reconcile([discussed], new HashSet<AlertKey> { AlertRules.Key(discussed) });
        var created = AlertRules.Apply(plan, Now);

        Assert.Empty(created);
        Assert.Empty(plan.ToResolve);
        Assert.Equal(Earlier, discussed.DiscussedAt);   // görüşüldü bilgisi silinmedi
        Assert.Equal(99, discussed.DiscussedInMeetingNoteId);
        Assert.Equal(Earlier, discussed.CreatedAt);
    }

    [Fact]
    public void Alert_is_resolved_when_condition_disappears()
    {
        var open = Alert(1, AlertType.LowGpa);

        var plan = AlertRules.Reconcile([open], new HashSet<AlertKey>());
        AlertRules.Apply(plan, Now);

        Assert.Equal(Now, open.ResolvedAt);
    }

    [Fact]
    public void Resolved_alert_is_reopened_when_condition_returns()
    {
        var resolved = Alert(1, AlertType.LowGpa, discussedAt: Earlier, noteId: 3, resolvedAt: Earlier);

        var plan = AlertRules.Reconcile([resolved], new HashSet<AlertKey> { AlertRules.Key(resolved) });
        var created = AlertRules.Apply(plan, Now);

        Assert.Empty(created);                          // kopya açılmaz, aynı kayıt yeniden açılır
        Assert.Null(resolved.ResolvedAt);
        Assert.Null(resolved.DiscussedAt);              // yeni durum yeniden görüşülmeli
        Assert.Null(resolved.DiscussedInMeetingNoteId);
        Assert.Equal(Now, resolved.CreatedAt);
    }

    [Fact]
    public void Already_resolved_alert_without_condition_is_left_alone()
    {
        var resolved = Alert(1, AlertType.LowGpa, resolvedAt: Earlier);

        var plan = AlertRules.Reconcile([resolved], new HashSet<AlertKey>());
        AlertRules.Apply(plan, Now);

        Assert.Equal(Earlier, resolved.ResolvedAt);
        Assert.Empty(plan.ToResolve);
    }

    private static Alert Alert(int studentId, AlertType type, DateTime? discussedAt = null,
        int? noteId = null, DateTime? resolvedAt = null) => new()
    {
        StudentId = studentId, Type = type, TermId = 10, CreatedAt = Earlier,
        DiscussedAt = discussedAt, DiscussedInMeetingNoteId = noteId, ResolvedAt = resolvedAt
    };
}
