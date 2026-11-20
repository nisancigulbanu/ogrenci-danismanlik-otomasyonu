using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Alerts;

/// <summary>Bir değerlendirmenin özeti.</summary>
public sealed record AlertEvaluationResult(int Created, int Reopened, int Resolved);

/// <summary>
/// Detay ekranındaki bir uyarı. Gösterilen değerler (GANO, devamsızlık, kaçıncı alış) uyarıda saklanmaz,
/// OBİS tablolarından o anki haliyle okunur. Discussed*: hangi görüşmede ele alındığı.
/// </summary>
public sealed record StudentAlertItem(
    int Id,
    AlertType Type,
    string? CourseCode,
    string? CourseName,
    decimal? Gpa,
    int? AbsenceCount,
    int? AbsenceLimit,
    int? AttemptNumber,
    DateTime CreatedAt,
    DateTime? DiscussedAt,
    DateOnly? DiscussedMeetingDate,
    IReadOnlyList<string>? MissingCourseCodes);

/// <summary>Elle takip: öğrencinin en son görüşme notunda takip işareti varsa doludur.</summary>
public sealed record FollowUpInfo(int MeetingNoteId, DateOnly MeetingDate, DateOnly? NextMeetingDate);

/// <summary>Öğrencinin kapanmamış uyarıları (açık önce, sonra en yeni) ve elle takip bilgisi.</summary>
public sealed record StudentAlerts(IReadOnlyList<StudentAlertItem> Items, FollowUpInfo? FollowUp, decimal GpaThreshold);

/// <summary>Bölüm uyarı eşikleri. IsDefault: bölüm henüz ayar kaydetmedi, varsayılanlar geçerli.</summary>
public sealed record AlertSettings(
    decimal GpaThreshold, int AbsenceMarginWeeks, int RepeatAttemptThreshold, int MissingCourseThreshold, bool IsDefault, DateTime? UpdatedAt);

public sealed record AlertSettingsRequest(decimal GpaThreshold, int AbsenceMarginWeeks, int RepeatAttemptThreshold, int MissingCourseThreshold);

/// <summary>Kaydedilen eşikler ve hemen ardından yapılan değerlendirmenin özeti.</summary>
public sealed record AlertSettingsUpdateResult(AlertSettings Settings, AlertEvaluationResult Evaluation);
