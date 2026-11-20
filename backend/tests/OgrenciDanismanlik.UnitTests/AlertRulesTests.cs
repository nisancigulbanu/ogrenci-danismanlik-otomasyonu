using OgrenciDanismanlik.Application.Alerts;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.UnitTests;

/// <summary>Uyarı kuralları (rapor F7: GANO, devamsızlık sınırına bir hafta kala, dersin ikinci tekrarı).</summary>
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

    [Theory]
    [InlineData(2, 4, 1, false)]  // 2 hafta kaldı
    [InlineData(3, 4, 1, true)]   // tasarımdaki örnek: 3 / 4 hafta → sınıra 1 hafta kala
    [InlineData(4, 4, 1, true)]   // sınırda
    [InlineData(5, 4, 1, true)]   // sınır aşıldı
    [InlineData(2, 4, 2, true)]   // bölüm marjı 2 hafta
    [InlineData(3, 4, 0, false)]  // marj 0: yalnızca sınıra ulaşınca
    public void Absence_near_limit_uses_margin_in_weeks(int count, int limit, int margin, bool expected)
    {
        Assert.Equal(expected, AlertRules.IsAbsenceNearLimit(count, limit, margin));
    }

    [Fact]
    public void Missing_absence_data_gives_no_alert()
    {
        Assert.False(AlertRules.IsAbsenceNearLimit(null, 4, 1));
        Assert.False(AlertRules.IsAbsenceNearLimit(3, null, 1));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]        // ilk tekrar: varsayılan eşikte uyarı yok ("Tekrar" rozeti yine gösterilir)
    [InlineData(3, true)]         // "aynı dersin ikinci tekrarı"
    [InlineData(4, true)]
    public void Repeat_alert_uses_default_threshold_of_third_attempt(int attempt, bool expected)
    {
        Assert.Equal(expected, AlertRules.IsRepeatOverThreshold(attempt, AlertRules.Defaults.RepeatAttemptThreshold));
    }

    [Fact]
    public void Defaults_match_report()
    {
        Assert.Equal(new AlertThresholds(2.00m, 1, 3, 1), AlertRules.Defaults);
        Assert.Null(AlertRules.ValidateThresholds(AlertRules.Defaults));
    }

    [Theory]
    [InlineData(0, 1, 3, 1)]
    [InlineData(4.01, 1, 3, 1)]
    [InlineData(2.005, 1, 3, 1)]  // en fazla iki ondalık
    [InlineData(2, -1, 3, 1)]
    [InlineData(2, 11, 3, 1)]
    [InlineData(2, 1, 1, 1)]      // her alış tekrar sayılamaz
    [InlineData(2, 1, 11, 1)]
    [InlineData(2, 1, 3, 0)]      // eksik ders eşiği en az 1
    [InlineData(2, 1, 3, 21)]
    public void Invalid_thresholds_are_rejected(double gpa, int margin, int repeat, int missing)
    {
        Assert.NotNull(AlertRules.ValidateThresholds(new AlertThresholds((decimal)gpa, margin, repeat, missing)));
    }

    [Fact]
    public void New_condition_creates_alert()
    {
        var key = new AlertKey(1, AlertType.LowGpa, 10, null);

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
        var discussed = Alert(1, AlertType.AbsenceNearLimit, courseId: 5, discussedAt: Earlier, noteId: 99);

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
        var resolved = Alert(1, AlertType.CourseRepeat, courseId: 7, discussedAt: Earlier, noteId: 3, resolvedAt: Earlier);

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

    private static Alert Alert(int studentId, AlertType type, int? courseId = null, DateTime? discussedAt = null,
        int? noteId = null, DateTime? resolvedAt = null) => new()
    {
        StudentId = studentId, Type = type, TermId = 10, CourseId = courseId, CreatedAt = Earlier,
        DiscussedAt = discussedAt, DiscussedInMeetingNoteId = noteId, ResolvedAt = resolvedAt
    };
}
