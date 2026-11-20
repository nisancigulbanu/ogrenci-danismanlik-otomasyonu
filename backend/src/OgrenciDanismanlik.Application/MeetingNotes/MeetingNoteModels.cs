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
    IReadOnlyList<int>? DiscussedAlertIds = null);

/// <summary>
/// Zaman çizelgesindeki bir not. Öğrenciye dönerken takip alanları (RequiresFollowUp, NextMeetingDate) boş bırakılır.
/// CanEdit/CanDelete sunucuda hesaplanır; arayüz yalnızca butonları gösterip gizler.
/// DiscussedAlertIds: bu notta ele alınan uyarılar (öğrenciye boş döner).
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
    DateOnly? NextMeetingDate,
    string AdvisorName,
    bool IsByFormerAdvisor,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    bool CanEdit,
    bool CanDelete,
    IReadOnlyList<int> DiscussedAlertIds);

/// <summary>Sayfalı not listesi; CanCreate, "Not ekle" butonunun gösterilip gösterilmeyeceğini belirtir.</summary>
public sealed record MeetingNoteList(
    IReadOnlyList<MeetingNoteItem> Items,
    int TotalCount,
    int Page,
    int PageSize,
    bool CanCreate);
