using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.MeetingNotes;

/// <summary>
/// Not ekleme/düzenleme isteği (ikisi aynı alanları kullanır).
/// DiscussedAlertIds: bu görüşmede ele alınan uyarılar; "görüşüldü" olarak bu nota bağlanır (Senaryo 6, adım 4).
/// </summary>
public sealed record MeetingNoteRequest(
    DateOnly MeetingDate,
    MeetingType MeetingType,
    MeetingTopic Topic,
    string Summary,
    string? Decision,
    string? NextStep,
    bool IsSharedWithStudent,
    bool RequiresFollowUp,
    DateOnly? NextMeetingDate,
    IReadOnlyList<int>? DiscussedAlertIds = null,
    string? FollowUpReason = null,
    string? TopicTitle = null);

/// <summary>
/// Danışmanın zaman çizelgesindeki bir not (yalnızca danışmana döner; öğrenci SharedNoteSummary alır).
/// CanEdit/CanDelete sunucuda hesaplanır; arayüz yalnızca butonları gösterip gizler.
/// DiscussedAlertIds: bu notta ele alınan uyarılar.
/// </summary>
public sealed record MeetingNoteItem(
    int Id,
    int StudentId,
    DateOnly MeetingDate,
    MeetingType MeetingType,
    MeetingTopic Topic,
    string Summary,
    string? Decision,
    string? NextStep,
    bool IsSharedWithStudent,
    bool RequiresFollowUp,
    string? FollowUpReason,
    DateOnly? NextMeetingDate,
    string AdvisorName,
    bool IsByFormerAdvisor,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    bool CanEdit,
    bool CanDelete,
    IReadOnlyList<int> DiscussedAlertIds,
    string? TopicTitle = null);

/// <summary>Sayfalı not listesi; CanCreate, "Not ekle" butonunun gösterilip gösterilmeyeceğini belirtir.</summary>
public sealed record MeetingNoteList(
    IReadOnlyList<MeetingNoteItem> Items,
    int TotalCount,
    int Page,
    int PageSize,
    bool CanCreate);

/// <summary>
/// Öğrenciyle paylaşılan bir notun öğrenciye görünen hali (K-20). Danışmanın iç bilgileri (takip işareti, sonraki görüşme
/// tarihi, ele alınan uyarılar, düzenleme yetkileri) bu tipte alan olarak hiç yoktur; boşaltmayı unutmak mümkün değildir.
/// </summary>
public sealed record SharedNoteSummary(
    int Id,
    DateOnly MeetingDate,
    MeetingType MeetingType,
    MeetingTopic Topic,
    string Summary,
    string? Decision,
    string? NextStep,
    string AdvisorName,
    string? TopicTitle = null);

/// <summary>Öğrencinin kendisiyle paylaşılan notları (sayfalı, en yeni önce).</summary>
public sealed record SharedNoteList(
    IReadOnlyList<SharedNoteSummary> Items,
    int TotalCount,
    int Page,
    int PageSize);
