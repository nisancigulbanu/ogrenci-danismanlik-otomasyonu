using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Appointments;

/// <summary>Danışmanın haftalık müsaitliği.</summary>
public sealed record AvailabilityResponse(int SlotMinutes, int BookingHorizonDays, IReadOnlyList<AvailabilityWindow> Windows);

/// <summary>Haftalık müsaitliğin tamamı (eskisinin yerine geçer).</summary>
public sealed record AvailabilityRequest(IReadOnlyList<AvailabilityWindow> Windows);

/// <summary>
/// Müsaitlik değişikliğinin etkisi (kaydetmeden önce): yeni aralıkların dışında kalacak, başlamamış bekleyen / önerilmiş /
/// onaylı randevular. Randevular silinmez; danışman kaydettikten sonra yeni saat önerebilir ya da iptal edebilir.
/// </summary>
public sealed record AvailabilityImpact(IReadOnlyList<AppointmentItem> OutsideAppointments);

public sealed record SlotItem(DateOnly Date, TimeOnly StartTime, TimeOnly EndTime, SlotState State);

/// <summary>Randevu ekranındaki danışman kartı (OBİS verisi).</summary>
public sealed record AppointmentAdvisorInfo(string Title, string FirstName, string LastName, string Email, string DepartmentName, string FacultyName);

/// <summary>
/// Bir haftanın randevu dilimleri. Öğrenci için aktif danışmanının, danışman için kendisinin dilimleridir.
/// Advisor boşsa öğrencinin atanmış danışmanı yoktur. FirstWeekStart / LastWeekStart: gezinilebilecek haftalar.
/// </summary>
public sealed record AppointmentSlots(
    DateOnly WeekStart,
    DateOnly FirstWeekStart,
    DateOnly LastWeekStart,
    int SlotMinutes,
    AppointmentAdvisorInfo? Advisor,
    IReadOnlyList<SlotItem> Slots,
    int OpenRequestCount,
    int MaxOpenRequests,
    bool CanRequest);

/// <summary>Randevu satırı. Can* bayrakları sunucuda hesaplanır; arayüz yalnızca düğmeleri gösterir/gizler.</summary>
public sealed record AppointmentItem(
    int Id,
    int StudentId,
    string StudentNumber,
    string StudentFirstName,
    string StudentLastName,
    string AdvisorName,
    DateOnly Date,
    TimeOnly StartTime,
    TimeOnly EndTime,
    DateOnly RequestedDate,
    TimeOnly RequestedStartTime,
    bool TimeChanged,
    MeetingType MeetingType,
    MeetingTopic Topic,
    string? TopicTitle,
    string? Description,
    string? ResponseNote,
    AppointmentStatus Status,
    EffectiveAppointmentStatus EffectiveStatus,
    string? CancelledByRole,
    DateTime CreatedAt,
    DateTime? RespondedAt,
    bool CanApprove,
    bool CanReject,
    bool CanPropose,
    bool CanAccept,
    bool CanCancel,
    bool CanMarkOutcome);

/// <summary>Randevu listesi görünümü.</summary>
public enum AppointmentView
{
    /// <summary>Tümü, en yeni tarih önce (öğrencinin "Taleplerim" tablosu).</summary>
    All,

    /// <summary>Danışmanın yanıtını bekleyen, süresi dolmamış talepler; en eskisi önce.</summary>
    Pending,

    /// <summary>Öğrencinin kabulünü bekleyen saat önerileri (süresi dolmamış).</summary>
    Proposed,

    /// <summary>Başlamamış onaylı randevular; en yakını önce.</summary>
    Upcoming,

    /// <summary>Saati geçmiş, "tamamlandı / gelmedi" işareti bekleyen onaylı randevular.</summary>
    Outcome,

    /// <summary>Sonuçlanmış kayıtlar: reddedilen, iptal, tamamlandı, gelmedi, süresi dolan.</summary>
    Past,

    /// <summary>
    /// Yalnızca danışman: müsait saatlerinin dışında kalmış (müsaitlik sonradan değişmiş), başlamamış bekleyen / önerilmiş /
    /// onaylı randevular; en yakını önce. Danışman bunlara yeni saat önerir ya da iptal eder.
    /// </summary>
    OutsideAvailability
}

public sealed record CreateAppointmentRequest(
    DateOnly Date,
    TimeOnly StartTime,
    MeetingType MeetingType,
    MeetingTopic Topic,
    string? Description,
    string? TopicTitle = null);

public sealed record ProposeAppointmentRequest(DateOnly Date, TimeOnly StartTime, string? Note);

/// <summary>Ret gerekçesi veya iptal açıklaması (danışmanın iptalinde zorunlu).</summary>
public sealed record AppointmentNoteRequest(string? Note);
