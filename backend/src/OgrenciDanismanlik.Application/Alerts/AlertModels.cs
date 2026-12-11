using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Alerts;

/// <summary>Bir değerlendirmenin özeti.</summary>
public sealed record AlertEvaluationResult(int Created, int Reopened, int Resolved);

/// <summary>
/// Detay ekranındaki bir uyarı. Gösterilen değer (GANO) uyarıda saklanmaz, OBİS verisinden o anki haliyle okunur.
/// Discussed*: hangi görüşmede ele alındığı.
/// </summary>
public sealed record StudentAlertItem(
    int Id,
    AlertType Type,
    decimal? Gpa,
    DateTime CreatedAt,
    DateTime? DiscussedAt,
    DateOnly? DiscussedMeetingDate);

/// <summary>Elle takip: öğrencinin en son görüşme notunda takip işareti varsa doludur.</summary>
/// FollowUpReason: takip nedeni (8.1); 8.1'den önce işaretlenmiş notlarda boş.
public sealed record FollowUpInfo(int MeetingNoteId, DateOnly MeetingDate, DateOnly? NextMeetingDate, string? FollowUpReason);

/// <summary>Öğrencinin kapanmamış uyarıları (açık önce, sonra en yeni) ve elle takip bilgisi.</summary>
public sealed record StudentAlerts(IReadOnlyList<StudentAlertItem> Items, FollowUpInfo? FollowUp, decimal GpaThreshold);
