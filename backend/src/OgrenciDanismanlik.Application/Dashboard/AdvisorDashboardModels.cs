using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Dashboard;

/// <summary>
/// Öğrencinin kapanmamış uyarılarının türe göre özeti (panel rozeti için).
/// Değerler saklanmaz, canlı okunur (K-33): Gpa → LowGpa, MaxAttempt → CourseRepeat, MissingCount → MissingMandatoryCourses.
/// UndiscussedCount: henüz bir görüşmede ele alınmamış uyarı sayısı.
/// </summary>
public sealed record DashboardAlertGroup(
    AlertType Type,
    int Count,
    int UndiscussedCount,
    decimal? Gpa,
    int? MaxAttempt,
    int? MissingCount);

/// <summary>
/// "Dikkat gerektiren öğrenciler" listesindeki satır. Alerts öncelik sırasındadır; ilki ana rozettir.
/// Alerts boşsa öğrenci yalnızca takip işareti nedeniyle listededir.
/// </summary>
public sealed record DashboardStudent(
    int Id,
    string StudentNumber,
    string FirstName,
    string LastName,
    int ClassYear,
    DateOnly? LastMeetingDate,
    bool RequiresFollowUp,
    IReadOnlyList<DashboardAlertGroup> Alerts);

/// <summary>
/// Takip işaretli en son nottaki planlanan görüşme. IsOverdue: tarih bugünden önce (görüşme gecikti).
/// </summary>
public sealed record PlannedMeeting(
    int StudentId,
    string StudentNumber,
    string FirstName,
    string LastName,
    DateOnly NextMeetingDate,
    bool IsOverdue,
    MeetingTopic Topic);

/// <summary>Paneldeki randevu satırı ("Bekleyen talepler" ve "Yaklaşan randevular" kartları).</summary>
public sealed record DashboardAppointment(
    int Id,
    int StudentId,
    string StudentNumber,
    string FirstName,
    string LastName,
    DateOnly Date,
    TimeOnly StartTime,
    MeetingType MeetingType,
    MeetingTopic Topic,
    DateTime CreatedAt);

/// <summary>
/// Danışman paneli (rapor Senaryo 1, Bölüm 12). Sayılar yalnızca danışmanın aktif atanmış, aktif öğrencilerini kapsar.
/// AttentionStudents / PlannedMeetings / PendingRequests / UpcomingAppointments ilk birkaç kayıttır; toplamları *Count alanlarındadır.
/// Randevular (3.1): süresi dolmamış bekleyen talepler (en eskisi önce) ve başlamamış onaylı randevular (en yakını önce).
/// NextSevenDaysCount: bugün dahil 7 gün içindeki onaylı randevu sayısı (başlık cümlesi için).
/// </summary>
public sealed record AdvisorDashboard(
    string AdvisorFirstName,
    DateOnly Today,
    int StudentCount,
    int? MinClassYear,
    int? MaxClassYear,
    int AttentionCount,
    IReadOnlyList<AlertType> AttentionAlertTypes,
    int FollowUpCount,
    int OverdueFollowUpCount,
    IReadOnlyList<DashboardStudent> AttentionStudents,
    int PlannedCount,
    IReadOnlyList<PlannedMeeting> PlannedMeetings,
    int PendingRequestCount,
    DateTime? OldestPendingCreatedAt,
    IReadOnlyList<DashboardAppointment> PendingRequests,
    int UpcomingCount,
    int NextSevenDaysCount,
    IReadOnlyList<DashboardAppointment> UpcomingAppointments);
