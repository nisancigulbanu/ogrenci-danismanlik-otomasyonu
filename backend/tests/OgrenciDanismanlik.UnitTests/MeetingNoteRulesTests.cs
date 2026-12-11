using OgrenciDanismanlik.Application.MeetingNotes;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.UnitTests;

public class MeetingNoteRulesTests
{
    private static readonly DateOnly Today = new(2026, 11, 18);

    private static MeetingNoteRequest FollowUp() =>
        Valid() with { RequiresFollowUp = true, FollowUpReason = "GANO düşüşü izlenecek." };

    private static MeetingNoteRequest Valid() => new(
        MeetingDate: Today.AddDays(-1),
        MeetingType: MeetingType.InPerson,
        Topic: MeetingTopic.AcademicStatus,
        Summary: "GANO konuşuldu.",
        Decision: null,
        NextStep: null,
        IsSharedWithStudent: false,
        RequiresFollowUp: false,
        NextMeetingDate: null);

    [Fact]
    public void Valid_request_passes()
    {
        Assert.Null(MeetingNoteRules.Validate(Valid(), Today));
        Assert.Null(MeetingNoteRules.Validate(Valid() with { MeetingDate = Today }, Today));   // bugünkü görüşme
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Empty_summary_is_rejected(string summary) =>
        Assert.Equal("Görüşme özeti boş olamaz.", MeetingNoteRules.Validate(Valid() with { Summary = summary }, Today));

    [Fact]
    public void Text_length_limits_are_enforced()
    {
        Assert.Null(MeetingNoteRules.Validate(Valid() with { Summary = new string('a', MeetingNoteRules.SummaryMaxLength) }, Today));
        Assert.NotNull(MeetingNoteRules.Validate(Valid() with { Summary = new string('a', MeetingNoteRules.SummaryMaxLength + 1) }, Today));
        Assert.NotNull(MeetingNoteRules.Validate(Valid() with { Decision = new string('a', MeetingNoteRules.DecisionMaxLength + 1) }, Today));
        Assert.NotNull(MeetingNoteRules.Validate(Valid() with { NextStep = new string('a', MeetingNoteRules.NextStepMaxLength + 1) }, Today));
    }

    [Fact]
    public void Future_or_too_old_meeting_date_is_rejected()
    {
        Assert.Equal("Görüşme tarihi ileri bir tarih olamaz.",
            MeetingNoteRules.Validate(Valid() with { MeetingDate = Today.AddDays(1) }, Today));
        Assert.Equal("Görüşme tarihi bir yıldan eski olamaz.",
            MeetingNoteRules.Validate(Valid() with { MeetingDate = Today.AddYears(-1).AddDays(-1) }, Today));
    }

    [Fact]
    public void Old_note_can_be_edited_when_its_date_is_unchanged()
    {
        var oldDate = Today.AddYears(-2);

        Assert.Null(MeetingNoteRules.Validate(Valid() with { MeetingDate = oldDate }, Today, originalMeetingDate: oldDate));
    }

    [Fact]
    public void Next_meeting_date_requires_follow_up_and_must_be_after_meeting()
    {
        var meeting = Today.AddDays(-1);

        Assert.Equal("Sonraki görüşme tarihi yalnızca takip işareti konulduğunda girilebilir.",
            MeetingNoteRules.Validate(Valid() with { NextMeetingDate = Today.AddDays(7) }, Today));
        Assert.Equal("Sonraki görüşme tarihi, görüşme tarihinden sonra olmalıdır.",
            MeetingNoteRules.Validate(FollowUp() with { NextMeetingDate = meeting }, Today));
        Assert.Null(MeetingNoteRules.Validate(FollowUp() with { NextMeetingDate = Today.AddDays(7) }, Today));
        Assert.Null(MeetingNoteRules.Validate(FollowUp(), Today));   // tarih isteğe bağlı
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Follow_up_requires_a_reason(string? reason)
    {
        Assert.Equal("Takip nedenini yazın.",
            MeetingNoteRules.Validate(Valid() with { RequiresFollowUp = true, FollowUpReason = reason }, Today));
    }

    [Fact]
    public void Follow_up_reason_has_a_maximum_length_and_is_ignored_without_follow_up()
    {
        var max = new string('a', MeetingNoteRules.FollowUpReasonMaxLength);
        Assert.Null(MeetingNoteRules.Validate(FollowUp() with { FollowUpReason = max }, Today));
        Assert.Equal($"Takip nedeni en fazla {MeetingNoteRules.FollowUpReasonMaxLength} karakter olabilir.",
            MeetingNoteRules.Validate(FollowUp() with { FollowUpReason = max + "a" }, Today));

        // Takip işareti yoksa neden denetlenmez; servis kaydederken siler
        Assert.Null(MeetingNoteRules.Validate(Valid() with { FollowUpReason = max + "a" }, Today));
    }

    [Fact]
    public void Undefined_enum_values_are_rejected()
    {
        // JSON'da sayı olarak gönderilen tanımsız değerler (ör. "meetingType": 99)
        Assert.NotNull(MeetingNoteRules.Validate(Valid() with { MeetingType = (MeetingType)99 }, Today));
        Assert.NotNull(MeetingNoteRules.Validate(Valid() with { Topic = (MeetingTopic)99 }, Today));
    }

    [Fact]
    public void Delete_window_is_24_hours_inclusive()
    {
        var created = new DateTime(2026, 11, 17, 10, 0, 0, DateTimeKind.Utc);

        Assert.True(MeetingNoteRules.IsWithinDeleteWindow(created, created.AddHours(23)));
        Assert.True(MeetingNoteRules.IsWithinDeleteWindow(created, created.AddHours(24)));
        Assert.False(MeetingNoteRules.IsWithinDeleteWindow(created, created.AddHours(24).AddSeconds(1)));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("  ", null)]
    [InlineData("  karar  ", "karar")]
    public void Optional_texts_are_normalized(string? input, string? expected) =>
        Assert.Equal(expected, MeetingNoteRules.Normalize(input));

    [Fact]
    public void Other_topic_requires_a_title_within_limit_and_other_topics_drop_it()
    {
        var other = Valid() with { Topic = MeetingTopic.Other };
        Assert.Equal("\"Diğer\" konusu için kısa bir konu başlığı yazın.", MeetingNoteRules.Validate(other, Today));
        Assert.Equal("\"Diğer\" konusu için kısa bir konu başlığı yazın.", MeetingNoteRules.Validate(other with { TopicTitle = "   " }, Today));

        var max = new string('a', MeetingNoteRules.TopicTitleMaxLength);
        Assert.Null(MeetingNoteRules.Validate(other with { TopicTitle = max }, Today));
        Assert.Equal($"Konu başlığı en fazla {MeetingNoteRules.TopicTitleMaxLength} karakter olabilir.",
            MeetingNoteRules.Validate(other with { TopicTitle = max + "a" }, Today));

        Assert.Equal("Çift anadal", MeetingNoteRules.TopicTitleFor(MeetingTopic.Other, "  Çift anadal  "));
        Assert.Null(MeetingNoteRules.TopicTitleFor(MeetingTopic.Career, "yok sayılır"));
    }
}
