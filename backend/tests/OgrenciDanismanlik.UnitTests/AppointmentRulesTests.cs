using OgrenciDanismanlik.Application.Appointments;
using OgrenciDanismanlik.Domain.Enums;
using static OgrenciDanismanlik.Application.Appointments.AppointmentRules;

namespace OgrenciDanismanlik.UnitTests;

public class AppointmentRulesTests
{
    private const int Slot = 20;

    // 26 Ekim 2026 pazartesi (tasarım 13'teki hafta)
    private static readonly DateOnly Monday = new(2026, 10, 26);
    private static readonly DateTime SundayNoon = new(2026, 10, 25, 12, 0, 0);

    private static AvailabilityWindow W(DayOfWeek day, int startHour, int startMinute, int endHour, int endMinute) =>
        new(day, new TimeOnly(startHour, startMinute), new TimeOnly(endHour, endMinute));

    private static SlotTime S(DateOnly date, int hour, int minute, int minutes = Slot) =>
        new(date, new TimeOnly(hour, minute), new TimeOnly(hour, minute).AddMinutes(minutes));

    // --- Çakışma ---

    [Fact]
    public void Overlapping_intervals_conflict()
    {
        var a = S(Monday, 10, 0, 40);
        var b = S(Monday, 10, 20);
        Assert.True(Overlaps(a.Start, a.End, b.Start, b.End));
        Assert.True(Overlaps(b.Start, b.End, a.Start, a.End));
    }

    [Fact]
    public void Same_slot_conflicts()
    {
        var a = S(Monday, 10, 0);
        Assert.True(Overlaps(a.Start, a.End, a.Start, a.End));
    }

    [Fact]
    public void Adjacent_slots_do_not_conflict()
    {
        var first = S(Monday, 10, 0);
        var second = S(Monday, 10, 20);
        Assert.False(Overlaps(first.Start, first.End, second.Start, second.End));
        Assert.False(Overlaps(second.Start, second.End, first.Start, first.End));
    }

    [Fact]
    public void Same_time_on_different_days_does_not_conflict()
    {
        Assert.False(IsTaken(S(Monday, 10, 0), [S(Monday.AddDays(1), 10, 0)]));
    }

    [Fact]
    public void Slot_is_taken_when_any_busy_interval_overlaps()
    {
        Assert.True(IsTaken(S(Monday, 10, 20), [S(Monday, 9, 0), S(Monday, 10, 20)]));
        Assert.False(IsTaken(S(Monday, 10, 20), [S(Monday, 10, 0), S(Monday, 10, 40)]));
    }

    // --- Izgara ve hafta ---

    [Theory]
    [InlineData(10, 0, true)]
    [InlineData(10, 20, true)]
    [InlineData(13, 40, true)]
    [InlineData(10, 10, false)]
    [InlineData(10, 30, false)]
    public void Grid_check(int hour, int minute, bool expected) =>
        Assert.Equal(expected, IsOnGrid(new TimeOnly(hour, minute), Slot));

    [Fact]
    public void Seconds_are_off_grid() => Assert.False(IsOnGrid(new TimeOnly(10, 0, 1), Slot));

    [Theory]
    [InlineData("2026-10-26", "2026-10-26")] // pazartesi
    [InlineData("2026-10-28", "2026-10-26")] // çarşamba
    [InlineData("2026-11-01", "2026-10-26")] // pazar → önceki pazartesi
    public void Week_starts_on_monday(string date, string expected) =>
        Assert.Equal(DateOnly.Parse(expected), WeekStart(DateOnly.Parse(date)));

    // --- Müsaitlik doğrulaması ---

    [Fact]
    public void Valid_availability_passes()
    {
        Assert.Null(ValidateAvailability(
            [W(DayOfWeek.Monday, 10, 0, 11, 0), W(DayOfWeek.Monday, 11, 0, 12, 0), W(DayOfWeek.Friday, 8, 0, 20, 0)], Slot));
        Assert.Null(ValidateAvailability([], Slot));
    }

    [Fact]
    public void Weekend_is_rejected() =>
        Assert.NotNull(ValidateAvailability([W(DayOfWeek.Saturday, 10, 0, 11, 0)], Slot));

    [Fact]
    public void End_must_be_after_start()
    {
        Assert.NotNull(ValidateAvailability([W(DayOfWeek.Monday, 11, 0, 10, 0)], Slot));
        Assert.NotNull(ValidateAvailability([W(DayOfWeek.Monday, 10, 0, 10, 0)], Slot));
    }

    [Fact]
    public void Outside_working_hours_is_rejected()
    {
        Assert.NotNull(ValidateAvailability([W(DayOfWeek.Monday, 7, 40, 9, 0)], Slot));
        Assert.NotNull(ValidateAvailability([W(DayOfWeek.Monday, 19, 0, 20, 20)], Slot));
    }

    [Fact]
    public void Off_grid_times_are_rejected()
    {
        Assert.NotNull(ValidateAvailability([W(DayOfWeek.Monday, 10, 10, 11, 0)], Slot));
        Assert.NotNull(ValidateAvailability([W(DayOfWeek.Monday, 10, 0, 10, 50)], Slot));
    }

    [Fact]
    public void Overlapping_windows_on_same_day_are_rejected()
    {
        Assert.NotNull(ValidateAvailability([W(DayOfWeek.Monday, 10, 0, 11, 0), W(DayOfWeek.Monday, 10, 40, 12, 0)], Slot));
        // Sıra fark etmez
        Assert.NotNull(ValidateAvailability([W(DayOfWeek.Monday, 10, 40, 12, 0), W(DayOfWeek.Monday, 10, 0, 11, 0)], Slot));
    }

    [Fact]
    public void Same_hours_on_different_days_are_allowed() =>
        Assert.Null(ValidateAvailability([W(DayOfWeek.Monday, 10, 0, 11, 0), W(DayOfWeek.Tuesday, 10, 0, 11, 0)], Slot));

    [Fact]
    public void Too_many_windows_are_rejected()
    {
        var windows = Enumerable.Range(0, MaxWindows + 1)
            .Select(i => W(DayOfWeek.Monday + i % 5, 8, 0, 8, 20))
            .ToList();
        Assert.NotNull(ValidateAvailability(windows, Slot));
    }

    // --- Dilim üretimi ---

    [Fact]
    public void Windows_are_split_into_slots_on_the_right_dates()
    {
        var slots = GenerateSlots([W(DayOfWeek.Wednesday, 14, 0, 15, 0), W(DayOfWeek.Monday, 10, 0, 10, 40)], Monday, Slot);

        Assert.Equal(
            [S(Monday, 10, 0), S(Monday, 10, 20), S(Monday.AddDays(2), 14, 0), S(Monday.AddDays(2), 14, 20), S(Monday.AddDays(2), 14, 40)],
            slots);
    }

    [Fact]
    public void Partial_slot_at_window_end_is_not_generated()
    {
        var slots = GenerateSlots([W(DayOfWeek.Monday, 10, 0, 10, 50)], Monday, Slot);
        Assert.Equal([S(Monday, 10, 0), S(Monday, 10, 20)], slots);
    }

    [Fact]
    public void Weekend_windows_generate_no_slots() =>
        Assert.Empty(GenerateSlots([W(DayOfWeek.Sunday, 10, 0, 11, 0)], Monday, Slot));

    [Fact]
    public void Slot_states()
    {
        var now = new DateTime(2026, 10, 26, 10, 20, 0);
        IReadOnlyCollection<SlotTime> busy = [S(Monday, 11, 0)];

        Assert.Equal(SlotState.Past, StateOf(S(Monday, 10, 0), now, busy));
        Assert.Equal(SlotState.Past, StateOf(S(Monday, 10, 20), now, busy));     // şu an başlıyor
        Assert.Equal(SlotState.Available, StateOf(S(Monday, 10, 40), now, busy));
        Assert.Equal(SlotState.Taken, StateOf(S(Monday, 11, 0), now, busy));
        // Saati geçmiş ama randevu alınmış dilim "dolu" kalır (ekranda üstü çizili); boş olan "geçmiş"
        Assert.Equal(SlotState.Taken, StateOf(S(Monday, 9, 40), now, [S(Monday, 9, 40)]));
        Assert.Equal(SlotState.Past, StateOf(S(Monday, 9, 40), now, busy));
    }

    // --- Talep edilen dilim ---

    private static readonly AvailabilityWindow[] MondayMorning = [W(DayOfWeek.Monday, 10, 0, 11, 0)];

    [Fact]
    public void Slot_inside_availability_is_valid() =>
        Assert.Null(ValidateSlot(Monday, new TimeOnly(10, 20), MondayMorning, Slot, SundayNoon, horizonDays: 28));

    [Fact]
    public void Slot_outside_availability_is_invalid()
    {
        Assert.NotNull(ValidateSlot(Monday, new TimeOnly(11, 0), MondayMorning, Slot, SundayNoon, 28));
        Assert.NotNull(ValidateSlot(Monday.AddDays(1), new TimeOnly(10, 0), MondayMorning, Slot, SundayNoon, 28));
    }

    [Fact]
    public void Off_grid_slot_is_invalid() =>
        Assert.NotNull(ValidateSlot(Monday, new TimeOnly(10, 10), MondayMorning, Slot, SundayNoon, 28));

    [Fact]
    public void Past_slot_is_invalid()
    {
        var now = new DateTime(2026, 10, 26, 10, 20, 0);
        Assert.NotNull(ValidateSlot(Monday, new TimeOnly(10, 0), MondayMorning, Slot, now, 28));
        Assert.NotNull(ValidateSlot(Monday, new TimeOnly(10, 20), MondayMorning, Slot, now, 28)); // başlamak üzere
        Assert.Null(ValidateSlot(Monday, new TimeOnly(10, 40), MondayMorning, Slot, now, 28));
    }

    [Fact]
    public void Slot_beyond_horizon_is_invalid()
    {
        Assert.Null(ValidateSlot(Monday.AddDays(28), new TimeOnly(10, 0), MondayMorning, Slot, new DateTime(2026, 10, 26, 9, 0, 0), 28));
        Assert.NotNull(ValidateSlot(Monday.AddDays(35), new TimeOnly(10, 0), MondayMorning, Slot, new DateTime(2026, 10, 26, 9, 0, 0), 28));
    }

    // --- Açık talep sınırı ---

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    [InlineData(3, false)]
    public void Open_request_limit_is_two(int open, bool expected) => Assert.Equal(expected, CanOpenNewRequest(open));

    // --- Durum geçişleri ---

    private static readonly DateTime Start = new(2026, 10, 28, 14, 0, 0);
    private static readonly DateTime Before = Start.AddHours(-1);
    private static readonly DateTime After = Start.AddMinutes(5);

    /// <summary>İzin verilen geçişlerin tam listesi: (durum, eylem, kim, başladıktan sonra mı).</summary>
    public static TheoryData<AppointmentStatus, AppointmentAction, AppointmentActor, bool> AllowedTransitions => new()
    {
        { AppointmentStatus.Pending, AppointmentAction.Approve, AppointmentActor.Advisor, false },
        { AppointmentStatus.Pending, AppointmentAction.Reject, AppointmentActor.Advisor, false },
        { AppointmentStatus.Proposed, AppointmentAction.Reject, AppointmentActor.Advisor, false },
        { AppointmentStatus.Pending, AppointmentAction.Propose, AppointmentActor.Advisor, false },
        { AppointmentStatus.Proposed, AppointmentAction.Propose, AppointmentActor.Advisor, false },
        { AppointmentStatus.Proposed, AppointmentAction.Accept, AppointmentActor.Student, false },
        { AppointmentStatus.Pending, AppointmentAction.Cancel, AppointmentActor.Student, false },
        { AppointmentStatus.Proposed, AppointmentAction.Cancel, AppointmentActor.Student, false },
        { AppointmentStatus.Approved, AppointmentAction.Cancel, AppointmentActor.Student, false },
        { AppointmentStatus.Approved, AppointmentAction.Cancel, AppointmentActor.Advisor, false },
        { AppointmentStatus.Approved, AppointmentAction.Complete, AppointmentActor.Advisor, true },
        { AppointmentStatus.Approved, AppointmentAction.NoShow, AppointmentActor.Advisor, true },
        { AppointmentStatus.NoShow, AppointmentAction.Complete, AppointmentActor.Advisor, true },
        { AppointmentStatus.Completed, AppointmentAction.NoShow, AppointmentActor.Advisor, true },
    };

    [Theory]
    [MemberData(nameof(AllowedTransitions))]
    public void Allowed_transitions(AppointmentStatus status, AppointmentAction action, AppointmentActor actor, bool afterStart)
    {
        Assert.True(CanTransition(status, action, actor, Start, afterStart ? After : Before));
        // Aynı geçiş zamanın yanlış tarafında reddedilir
        Assert.False(CanTransition(status, action, actor, Start, afterStart ? Before : After));
    }

    [Fact]
    public void Every_other_transition_is_rejected()
    {
        var allowed = AllowedTransitions.Select(row => ((AppointmentStatus)row[0], (AppointmentAction)row[1], (AppointmentActor)row[2]))
            .ToHashSet();
        foreach (var status in Enum.GetValues<AppointmentStatus>())
        foreach (var action in Enum.GetValues<AppointmentAction>())
        foreach (var actor in Enum.GetValues<AppointmentActor>())
        {
            if (allowed.Contains((status, action, actor)))
            {
                continue;
            }
            Assert.False(CanTransition(status, action, actor, Start, Before), $"{status} {action} {actor} (önce)");
            Assert.False(CanTransition(status, action, actor, Start, After), $"{status} {action} {actor} (sonra)");
        }
    }

    [Fact]
    public void Advisor_can_propose_for_approved_appointment_only_when_it_is_outside_availability()
    {
        Assert.True(CanTransition(AppointmentStatus.Approved, AppointmentAction.Propose, AppointmentActor.Advisor, Start, Before, outsideAvailability: true));
        Assert.False(CanTransition(AppointmentStatus.Approved, AppointmentAction.Propose, AppointmentActor.Advisor, Start, After, outsideAvailability: true));
        Assert.False(CanTransition(AppointmentStatus.Approved, AppointmentAction.Propose, AppointmentActor.Advisor, Start, Before));
        Assert.False(CanTransition(AppointmentStatus.Approved, AppointmentAction.Propose, AppointmentActor.Student, Start, Before, outsideAvailability: true));
        // Diğer geçişler bayraktan etkilenmez
        Assert.False(CanTransition(AppointmentStatus.Rejected, AppointmentAction.Propose, AppointmentActor.Advisor, Start, Before, outsideAvailability: true));
    }

    [Fact]
    public void Appointment_is_within_availability_only_on_a_generated_slot()
    {
        IReadOnlyList<AvailabilityWindow> windows = [W(DayOfWeek.Monday, 10, 0, 11, 0)];

        Assert.True(IsWithinAvailability(Monday, new TimeOnly(10, 40), windows, Slot));
        Assert.False(IsWithinAvailability(Monday, new TimeOnly(11, 0), windows, Slot));       // aralığın bitişi
        Assert.False(IsWithinAvailability(Monday, new TimeOnly(10, 10), windows, Slot));      // ızgara dışı
        Assert.False(IsWithinAvailability(Monday.AddDays(1), new TimeOnly(10, 0), windows, Slot));
        Assert.True(IsWithinAvailability(Monday.AddDays(7), new TimeOnly(10, 0), windows, Slot));  // her hafta
        Assert.False(IsWithinAvailability(Monday, new TimeOnly(10, 0), [], Slot));
    }

    [Fact]
    public void Student_cannot_approve_and_advisor_cannot_accept()
    {
        Assert.False(CanTransition(AppointmentStatus.Pending, AppointmentAction.Approve, AppointmentActor.Student, Start, Before));
        Assert.False(CanTransition(AppointmentStatus.Proposed, AppointmentAction.Accept, AppointmentActor.Advisor, Start, Before));
    }

    [Fact]
    public void Outcome_can_be_marked_exactly_at_start() =>
        Assert.True(CanTransition(AppointmentStatus.Approved, AppointmentAction.Complete, AppointmentActor.Advisor, Start, Start));

    [Theory]
    [InlineData(AppointmentAction.Approve, AppointmentStatus.Approved)]
    [InlineData(AppointmentAction.Accept, AppointmentStatus.Approved)]
    [InlineData(AppointmentAction.Reject, AppointmentStatus.Rejected)]
    [InlineData(AppointmentAction.Propose, AppointmentStatus.Proposed)]
    [InlineData(AppointmentAction.Cancel, AppointmentStatus.Cancelled)]
    [InlineData(AppointmentAction.Complete, AppointmentStatus.Completed)]
    [InlineData(AppointmentAction.NoShow, AppointmentStatus.NoShow)]
    public void Target_status(AppointmentAction action, AppointmentStatus expected) => Assert.Equal(expected, TargetStatus(action));

    // --- Hesaplanan durum ---

    [Theory]
    [InlineData(AppointmentStatus.Pending, false, EffectiveAppointmentStatus.Pending)]
    [InlineData(AppointmentStatus.Pending, true, EffectiveAppointmentStatus.Expired)]
    [InlineData(AppointmentStatus.Proposed, false, EffectiveAppointmentStatus.Proposed)]
    [InlineData(AppointmentStatus.Proposed, true, EffectiveAppointmentStatus.Expired)]
    [InlineData(AppointmentStatus.Approved, false, EffectiveAppointmentStatus.Approved)]
    [InlineData(AppointmentStatus.Approved, true, EffectiveAppointmentStatus.AwaitingOutcome)]
    [InlineData(AppointmentStatus.Rejected, true, EffectiveAppointmentStatus.Rejected)]
    [InlineData(AppointmentStatus.Cancelled, true, EffectiveAppointmentStatus.Cancelled)]
    [InlineData(AppointmentStatus.Completed, true, EffectiveAppointmentStatus.Completed)]
    [InlineData(AppointmentStatus.NoShow, true, EffectiveAppointmentStatus.NoShow)]
    public void Effective_status(AppointmentStatus status, bool started, EffectiveAppointmentStatus expected) =>
        Assert.Equal(expected, EffectiveStatus(status, Start, started ? After : Before));

    [Fact]
    public void Slot_holding_statuses_match_database_filter() =>
        Assert.Equal([AppointmentStatus.Pending, AppointmentStatus.Proposed, AppointmentStatus.Approved], SlotHoldingStatuses);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Other_topic_requires_a_title(string? title) =>
        Assert.Equal("\"Diğer\" konusu için konu başlığını yazın.", ValidateTopicTitle(MeetingTopic.Other, title));

    [Fact]
    public void Topic_title_has_a_maximum_length()
    {
        var max = new string('a', TopicTitleMaxLength);
        Assert.Null(ValidateTopicTitle(MeetingTopic.Other, max));
        Assert.Equal($"Konu başlığı en fazla {TopicTitleMaxLength} karakter olabilir.", ValidateTopicTitle(MeetingTopic.Other, max + "a"));
    }

    [Fact]
    public void Topic_title_is_kept_only_for_other_topic()
    {
        // Başka konularda başlık denetlenmez ve kaydedilmez
        Assert.Null(ValidateTopicTitle(MeetingTopic.Career, null));
        Assert.Null(ValidateTopicTitle(MeetingTopic.Career, new string('a', TopicTitleMaxLength + 1)));
        Assert.Null(TopicTitleFor(MeetingTopic.Career, "Yatay geçiş"));
        Assert.Equal("Yatay geçiş", TopicTitleFor(MeetingTopic.Other, "  Yatay geçiş  "));
        Assert.Null(TopicTitleFor(MeetingTopic.Other, "   "));
    }
}
