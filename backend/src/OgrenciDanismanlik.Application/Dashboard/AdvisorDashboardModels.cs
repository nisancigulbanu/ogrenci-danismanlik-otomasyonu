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

/// <summary>
/// Danışman paneli (rapor Senaryo 1, Bölüm 12). Sayılar yalnızca danışmanın aktif atanmış, aktif öğrencilerini kapsar.
/// AttentionStudents / PlannedMeetings ilk birkaç kayıttır; toplamları AttentionCount / PlannedCount'tadır.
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
    IReadOnlyList<PlannedMeeting> PlannedMeetings);
