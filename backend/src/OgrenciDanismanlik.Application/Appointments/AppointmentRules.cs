using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Appointments;

/// <summary>Haftalık müsaitlik aralığı (ör. Pazartesi 10:00–11:00).</summary>
public sealed record AvailabilityWindow(DayOfWeek DayOfWeek, TimeOnly StartTime, TimeOnly EndTime);

/// <summary>Belirli bir güne ait randevu dilimi (duvar saati).</summary>
public sealed record SlotTime(DateOnly Date, TimeOnly StartTime, TimeOnly EndTime)
{
    public DateTime Start => Date.ToDateTime(StartTime);
    public DateTime End => Date.ToDateTime(EndTime);
}

public enum SlotState
{
    Available,

    /// <summary>Bekleyen, önerilmiş veya onaylı bir randevu bu dilimi tutuyor (saati geçmiş olsa da: randevu alınmış).</summary>
    Taken,

    /// <summary>Saati geçti (veya şu an başlıyor) ve randevu alınmamış.</summary>
    Past
}

public enum AppointmentAction
{
    Approve,
    Reject,
    Propose,
    Accept,
    Cancel,
    Complete,
    NoShow
}

public enum AppointmentActor
{
    Student,
    Advisor
}

/// <summary>Ekranda gösterilen durum: saklanan durum + saate göre hesaplanan iki durum (saklanmaz).</summary>
public enum EffectiveAppointmentStatus
{
    Pending,
    Proposed,
    Approved,
    Rejected,
    Cancelled,
    Completed,
    NoShow,

    /// <summary>Yanıtlanmadan saati geçmiş talep ("Süresi doldu").</summary>
    Expired,

    /// <summary>Saati geçmiş, danışmanın "tamamlandı / gelmedi" işaretini bekleyen onaylı randevu.</summary>
    AwaitingOutcome
}

/// <summary>
/// Randevu sisteminin saf kuralları (veritabanından bağımsız, birim testli).
/// Saatler uygulamanın saat dilimindeki duvar saatidir; "şimdi" IAppClock.LocalNow'dan gelir.
/// </summary>
public static class AppointmentRules
{
    public const int DescriptionMaxLength = 500;
    public const int ResponseNoteMaxLength = 500;
    public const int TopicTitleMaxLength = 100;

    /// <summary>Bir öğrencinin aynı anda en fazla açık (bekleyen + saat önerilmiş) talep sayısı.</summary>
    public const int MaxOpenRequests = 2;

    /// <summary>Bir danışmanın en fazla haftalık aralık sayısı (form ve veri boyutu için üst sınır).</summary>
    public const int MaxWindows = 30;

    public static readonly TimeOnly DayStart = new(8, 0);
    public static readonly TimeOnly DayEnd = new(20, 0);

    /// <summary>Dilimi tutan (başka talebe kapatan) durumlar. Veritabanındaki unique index filtresiyle aynıdır.</summary>
    public static readonly AppointmentStatus[] SlotHoldingStatuses =
        [AppointmentStatus.Pending, AppointmentStatus.Proposed, AppointmentStatus.Approved];

    /// <summary>Açık talep: danışmanın ya da öğrencinin yanıtını bekliyor.</summary>
    public static readonly AppointmentStatus[] OpenStatuses = [AppointmentStatus.Pending, AppointmentStatus.Proposed];

    /// <summary>Yalnızca hafta içi randevu verilir.</summary>
    public static bool IsWorkDay(DayOfWeek day) => day is >= DayOfWeek.Monday and <= DayOfWeek.Friday;

    /// <summary>İki zaman aralığı çakışıyor mu? Uç uca eklenen aralıklar (10:00–10:20 ve 10:20–10:40) çakışmaz.</summary>
    public static bool Overlaps(DateTime aStart, DateTime aEnd, DateTime bStart, DateTime bEnd) => aStart < bEnd && bStart < aEnd;

    /// <summary>Saat dilim ızgarasında mı? (20 dk için 10:00, 10:20, 10:40 …)</summary>
    public static bool IsOnGrid(TimeOnly time, int slotMinutes) => time.Ticks % TimeSpan.FromMinutes(slotMinutes).Ticks == 0;

    /// <summary>Tarihin içinde bulunduğu haftanın pazartesisi.</summary>
    public static DateOnly WeekStart(DateOnly date) => date.AddDays(-(((int)date.DayOfWeek + 6) % 7));

    /// <summary>Danışmanın girdiği haftalık aralıkları denetler. Geçerliyse null, değilse Türkçe hata mesajı.</summary>
    public static string? ValidateAvailability(IReadOnlyList<AvailabilityWindow> windows, int slotMinutes)
    {
        if (windows.Count > MaxWindows)
        {
            return $"En fazla {MaxWindows} müsaitlik aralığı tanımlanabilir.";
        }
        foreach (var w in windows)
        {
            if (!IsWorkDay(w.DayOfWeek))
            {
                return "Müsaitlik yalnızca hafta içi günlere tanımlanabilir.";
            }
            if (w.EndTime <= w.StartTime)
            {
                return "Aralığın bitiş saati başlangıç saatinden sonra olmalıdır.";
            }
            if (w.StartTime < DayStart || w.EndTime > DayEnd)
            {
                return $"Müsaitlik {DayStart:HH\\:mm}–{DayEnd:HH\\:mm} arasında olmalıdır.";
            }
            if (!IsOnGrid(w.StartTime, slotMinutes) || !IsOnGrid(w.EndTime, slotMinutes))
            {
                return $"Saatler {slotMinutes} dakikalık dilimlere uymalıdır (ör. 10:00, 10:{slotMinutes:00}).";
            }
        }

        var overlapping = windows
            .GroupBy(w => w.DayOfWeek)
            .Any(day => day.OrderBy(w => w.StartTime).Zip(day.OrderBy(w => w.StartTime).Skip(1))
                .Any(pair => pair.First.EndTime > pair.Second.StartTime));
        return overlapping ? "Aynı gün içindeki müsaitlik aralıkları çakışamaz." : null;
    }

    /// <summary>Haftalık aralıkları, verilen haftanın (pazartesi başlangıçlı) günlerine ait dilimlere böler; tarih ve saat sırasıyla.</summary>
    public static IReadOnlyList<SlotTime> GenerateSlots(IEnumerable<AvailabilityWindow> windows, DateOnly weekStart, int slotMinutes)
    {
        var length = TimeSpan.FromMinutes(slotMinutes);
        var slots = new List<SlotTime>();
        foreach (var w in windows.Where(w => IsWorkDay(w.DayOfWeek)))
        {
            var date = weekStart.AddDays((int)w.DayOfWeek - 1);
            for (var start = w.StartTime; start.Add(length) <= w.EndTime && start.Add(length) > start; start = start.Add(length))
            {
                slots.Add(new SlotTime(date, start, start.Add(length)));
            }
        }
        return slots.Distinct().OrderBy(s => s.Date).ThenBy(s => s.StartTime).ToList();
    }

    /// <summary>
    /// Döneme göre müsaitlik (8.5): haftanın her günü kendi döneminin programından dilimlere bölünür. Hafta iki döneme
    /// yayılırsa (ör. ocak sonu – şubat başı) pazartesi güzün, cuma baharın saatlerini alabilir.
    /// </summary>
    public static IReadOnlyList<SlotTime> GenerateSlots(AvailabilitySchedule schedule, DateOnly weekStart, int slotMinutes) =>
        Enumerable.Range(0, 5)
            .Select(weekStart.AddDays)
            .SelectMany(date => GenerateSlots(
                schedule.WindowsFor(date).Where(w => w.DayOfWeek == date.DayOfWeek), weekStart, slotMinutes))
            .OrderBy(s => s.Date).ThenBy(s => s.StartTime)
            .ToList();

    /// <summary>Randevu, tarihinin dönemindeki programın dilimlerinden birine denk geliyor mu?</summary>
    public static bool IsWithinAvailability(DateOnly date, TimeOnly startTime, AvailabilitySchedule schedule, int slotMinutes) =>
        IsWithinAvailability(date, startTime, schedule.WindowsFor(date), slotMinutes);

    /// <summary>ValidateSlot, tarihin dönemindeki programla.</summary>
    public static string? ValidateSlot(
        DateOnly date, TimeOnly startTime, AvailabilitySchedule schedule, int slotMinutes, DateTime now, int horizonDays) =>
        ValidateSlot(date, startTime, schedule.WindowsFor(date), slotMinutes, now, horizonDays);

    /// <summary>
    /// Randevu danışmanın haftalık müsait dilimlerinden birine denk geliyor mu? Müsaitlik sonradan değiştirilirse
    /// mevcut randevular silinmez; bu denetimle "müsait saatlerin dışında kalan" randevular bulunur (danışmana bildirilir).
    /// </summary>
    public static bool IsWithinAvailability(DateOnly date, TimeOnly startTime, IEnumerable<AvailabilityWindow> windows, int slotMinutes) =>
        GenerateSlots(windows, WeekStart(date), slotMinutes).Any(s => s.Date == date && s.StartTime == startTime);

    /// <summary>Dilim, dilimi tutan randevulardan biriyle çakışıyor mu?</summary>
    public static bool IsTaken(SlotTime slot, IEnumerable<SlotTime> busy) =>
        busy.Any(b => Overlaps(slot.Start, slot.End, b.Start, b.End));

    /// <summary>
    /// Dolu dilim (saati geçmiş olsa da) "dolu", saati geçmiş boş dilim "geçmiş", diğerleri "müsait". Ekranda ikisi de
    /// seçilemez; dolu olan üstü çizili, yalnızca saati geçen soluk gösterilir.
    /// </summary>
    public static SlotState StateOf(SlotTime slot, DateTime now, IReadOnlyCollection<SlotTime> busy) =>
        IsTaken(slot, busy) ? SlotState.Taken
        : slot.Start <= now ? SlotState.Past
        : SlotState.Available;

    /// <summary>
    /// Talep edilen ya da önerilen saat randevuya uygun mu? Danışmanın müsait dilimlerinden biri olmalı, gelecekte ve
    /// rezervasyon ufku içinde olmalı. Doluluk ayrıca kontrol edilir (IsTaken; çakışma 409 olarak döner).
    /// </summary>
    public static string? ValidateSlot(
        DateOnly date, TimeOnly startTime, IReadOnlyCollection<AvailabilityWindow> windows, int slotMinutes,
        DateTime now, int horizonDays)
    {
        var slot = new SlotTime(date, startTime, startTime.AddMinutes(slotMinutes));
        if (slot.Start <= now)
        {
            return "Geçmiş bir saate randevu verilemez.";
        }
        if (date > DateOnly.FromDateTime(now).AddDays(horizonDays))
        {
            return $"Randevu en fazla {horizonDays} gün sonrası için alınabilir.";
        }
        var isAvailableSlot = GenerateSlots(windows, WeekStart(date), slotMinutes).Contains(slot);
        return isAvailableSlot ? null : "Seçilen saat danışmanın müsait saatlerinden biri değil.";
    }

    public static bool CanOpenNewRequest(int openRequestCount) => openRequestCount < MaxOpenRequests;

    /// <summary>
    /// Durum geçişleri. Yanıt ve iptal randevu başlamadan, "tamamlandı / gelmedi" ancak randevu başladıktan sonra yapılabilir.
    /// Completed ile NoShow arasında düzeltme serbesttir.
    /// Onaylı randevuya yeni saat önerilmesi yalnızca randevu danışmanın müsait saatlerinin dışında kaldıysa
    /// (danışman müsaitliğini sonradan değiştirdiyse) mümkündür; randevu öğrencinin yanıtını bekleyen öneriye döner.
    /// </summary>
    public static bool CanTransition(
        AppointmentStatus status, AppointmentAction action, AppointmentActor actor, DateTime start, DateTime now,
        bool outsideAvailability = false)
    {
        var started = start <= now;
        return (actor, action, status) switch
        {
            (AppointmentActor.Advisor, AppointmentAction.Propose, AppointmentStatus.Approved) => outsideAvailability && !started,
            (AppointmentActor.Advisor, AppointmentAction.Approve, AppointmentStatus.Pending) => !started,
            (AppointmentActor.Advisor, AppointmentAction.Reject, AppointmentStatus.Pending or AppointmentStatus.Proposed) => !started,
            (AppointmentActor.Advisor, AppointmentAction.Propose, AppointmentStatus.Pending or AppointmentStatus.Proposed) => !started,
            (AppointmentActor.Student, AppointmentAction.Accept, AppointmentStatus.Proposed) => !started,
            (AppointmentActor.Student, AppointmentAction.Cancel,
                AppointmentStatus.Pending or AppointmentStatus.Proposed or AppointmentStatus.Approved) => !started,
            (AppointmentActor.Advisor, AppointmentAction.Cancel, AppointmentStatus.Approved) => !started,
            (AppointmentActor.Advisor, AppointmentAction.Complete, AppointmentStatus.Approved or AppointmentStatus.NoShow) => started,
            (AppointmentActor.Advisor, AppointmentAction.NoShow, AppointmentStatus.Approved or AppointmentStatus.Completed) => started,
            _ => false
        };
    }

    /// <summary>Eylemin sonucunda geçilen durum.</summary>
    public static AppointmentStatus TargetStatus(AppointmentAction action) => action switch
    {
        AppointmentAction.Approve or AppointmentAction.Accept => AppointmentStatus.Approved,
        AppointmentAction.Reject => AppointmentStatus.Rejected,
        AppointmentAction.Propose => AppointmentStatus.Proposed,
        AppointmentAction.Cancel => AppointmentStatus.Cancelled,
        AppointmentAction.Complete => AppointmentStatus.Completed,
        AppointmentAction.NoShow => AppointmentStatus.NoShow,
        _ => throw new ArgumentOutOfRangeException(nameof(action))
    };

    /// <summary>Ekranda gösterilecek durum: saati geçmiş açık talep "süresi doldu", saati geçmiş onaylı randevu "sonuç bekliyor".</summary>
    public static EffectiveAppointmentStatus EffectiveStatus(AppointmentStatus status, DateTime start, DateTime now)
    {
        var started = start <= now;
        return status switch
        {
            AppointmentStatus.Pending or AppointmentStatus.Proposed when started => EffectiveAppointmentStatus.Expired,
            AppointmentStatus.Approved when started => EffectiveAppointmentStatus.AwaitingOutcome,
            AppointmentStatus.Pending => EffectiveAppointmentStatus.Pending,
            AppointmentStatus.Proposed => EffectiveAppointmentStatus.Proposed,
            AppointmentStatus.Approved => EffectiveAppointmentStatus.Approved,
            AppointmentStatus.Rejected => EffectiveAppointmentStatus.Rejected,
            AppointmentStatus.Cancelled => EffectiveAppointmentStatus.Cancelled,
            AppointmentStatus.Completed => EffectiveAppointmentStatus.Completed,
            AppointmentStatus.NoShow => EffectiveAppointmentStatus.NoShow,
            _ => throw new ArgumentOutOfRangeException(nameof(status))
        };
    }

    /// <summary>Boş veya yalnızca boşluk olan metin null olur.</summary>
    public static string? Normalize(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    /// <summary>
    /// "Diğer" konusunun başlığını denetler (8.1): "Diğer" seçildiyse başlık zorunlu ve en fazla TopicTitleMaxLength karakter.
    /// Başka konularda başlık denetlenmez (kaydedilirken TopicTitleFor ile atılır). Geçerliyse null, değilse Türkçe mesaj.
    /// </summary>
    public static string? ValidateTopicTitle(MeetingTopic topic, string? title)
    {
        if (topic != MeetingTopic.Other)
        {
            return null;
        }
        var normalized = Normalize(title);
        if (normalized is null)
        {
            return "\"Diğer\" konusu için konu başlığını yazın.";
        }
        return normalized.Length > TopicTitleMaxLength
            ? $"Konu başlığı en fazla {TopicTitleMaxLength} karakter olabilir."
            : null;
    }

    /// <summary>Kaydedilecek başlık: yalnızca "Diğer" konusunda tutulur.</summary>
    public static string? TopicTitleFor(MeetingTopic topic, string? title) => topic == MeetingTopic.Other ? Normalize(title) : null;
}
