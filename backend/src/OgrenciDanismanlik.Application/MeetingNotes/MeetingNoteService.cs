using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Students;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;

namespace OgrenciDanismanlik.Application.MeetingNotes;

public interface IMeetingNoteService
{
    Task<ServiceResult<MeetingNoteList>> ListAsync(int studentId, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<ServiceResult<SharedNoteList>> ListSharedForCurrentStudentAsync(int page, int pageSize, CancellationToken cancellationToken = default);
    Task<ServiceResult<MeetingNoteItem>> CreateAsync(int studentId, MeetingNoteRequest request, CancellationToken cancellationToken = default);
    Task<ServiceResult<MeetingNoteItem>> UpdateAsync(int noteId, MeetingNoteRequest request, CancellationToken cancellationToken = default);
    Task<ServiceResult<bool>> DeleteAsync(int noteId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Görüşme notları (rapor F6). Yetki kuralları:
/// - Öğrenciye erişim her zaman IStudentAccessPolicy'den geçer (öğrenci → kendisi, danışman → aktif atanmış öğrencileri).
/// - Öğrenci yalnızca kendisiyle paylaşılan notları, ayrı bir uç noktadan ve takip/uyarı alanları olmayan ayrı bir tiple
///   (SharedNoteSummary) görür. Tam not listesi (ListAsync) danışmana ve bölüm yetkilisine (kendi bölümü, salt okunur) döner.
/// - Aktif danışman, önceki danışmanların notları dahil tüm geçmişi görür.
/// - Notu yalnızca yazan danışman, öğrencinin hâlâ aktif danışmanıysa düzenler; silme ayrıca ilk 24 saatle sınırlıdır.
/// - Yazarın unvanı ve adı not yazılırken nota kopyalanır (AuthorTitle/AuthorFullName); ekranda bu kopya gösterilir.
/// </summary>
public class MeetingNoteService(
    IApplicationDbContext db,
    IStudentAccessPolicy accessPolicy,
    ICurrentUser currentUser,
    IAuditLogger audit,
    IAppClock clock) : IMeetingNoteService
{
    private const int MaxPageSize = 50;

    public async Task<ServiceResult<MeetingNoteList>> ListAsync(
        int studentId, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        // Öğrenci kendi notlarını ListSharedForCurrentStudentAsync ile alır (takip ve uyarı alanları yapısal olarak yok).
        // Bölüm yetkilisi kendi bölümündeki öğrencilerin notlarını salt okunur görür (bölüm sınırı erişim politikasında).
        var isAdvisor = currentUser.IsInRole(Roles.Advisor);
        if (!isAdvisor && !currentUser.IsInRole(Roles.DepartmentAdmin))
        {
            return Fail<MeetingNoteList>(ServiceError.Forbidden,
                "Tam görüşme notu listesini yalnızca öğrencinin danışmanı ve bölüm yetkilisi görebilir.");
        }
        var denied = await CheckStudentAccessAsync<MeetingNoteList>(studentId, cancellationToken);
        if (denied is not null)
        {
            return denied;
        }

        var notes = db.MeetingNotes.AsNoTracking().Where(n => n.StudentId == studentId);

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);
        var totalCount = await notes.CountAsync(cancellationToken);
        var entities = await notes
            .OrderByDescending(n => n.MeetingDate).ThenByDescending(n => n.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var activeAdvisorId = await ActiveAdvisorIdAsync(studentId, cancellationToken);
        var discussed = await DiscussedAlertIdsAsync(entities.Select(n => n.Id).ToList(), cancellationToken);
        var items = entities.Select(n => ToItem(n, activeAdvisorId, discussed)).ToList();

        await audit.LogAsync(AuditActions.StudentViewed, currentUser.UserId, nameof(Student), studentId.ToString(),
            details: "Görüşme notları", cancellationToken: cancellationToken);

        // Erişim kontrolünden geçen danışman zaten aktif danışmandır; bölüm yetkilisi not yazamaz
        return ServiceResult<MeetingNoteList>.Ok(new MeetingNoteList(items, totalCount, page, pageSize, CanCreate: isAdvisor));
    }

    public async Task<ServiceResult<SharedNoteList>> ListSharedForCurrentStudentAsync(
        int page, int pageSize, CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsInRole(Roles.Student) || currentUser.StudentId is not { } studentId)
        {
            return Fail<SharedNoteList>(ServiceError.Forbidden, "Bu liste yalnızca öğrencinin kendisi içindir.");
        }
        var denied = await CheckStudentAccessAsync<SharedNoteList>(studentId, cancellationToken);
        if (denied is not null)
        {
            return denied;
        }

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);
        var notes = SharedNoteQueries.ForStudent(db, studentId);
        var totalCount = await notes.CountAsync(cancellationToken);
        var items = await notes.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);

        await audit.LogAsync(AuditActions.StudentViewed, currentUser.UserId, nameof(Student), studentId.ToString(),
            details: "Görüşme notları", cancellationToken: cancellationToken);

        return ServiceResult<SharedNoteList>.Ok(new SharedNoteList(items, totalCount, page, pageSize));
    }

    public async Task<ServiceResult<MeetingNoteItem>> CreateAsync(
        int studentId, MeetingNoteRequest request, CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsInRole(Roles.Advisor) || currentUser.AdvisorId is not { } advisorId)
        {
            return Fail<MeetingNoteItem>(ServiceError.Forbidden, "Görüşme notunu yalnızca öğrencinin danışmanı ekleyebilir.");
        }
        var denied = await CheckStudentAccessAsync<MeetingNoteItem>(studentId, cancellationToken);
        if (denied is not null)
        {
            return denied;
        }
        if (MeetingNoteRules.Validate(request, Today()) is { } error)
        {
            return Fail<MeetingNoteItem>(ServiceError.Validation, error);
        }
        var (linked, selected, alertError) = await LoadAlertSelectionAsync(studentId, request.DiscussedAlertIds, noteId: null, cancellationToken);
        if (alertError is not null)
        {
            return Fail<MeetingNoteItem>(ServiceError.Validation, alertError);
        }

        // Yazarın o anki unvanı ve adı nota kopyalanır (danışman ayrılsa/unvanı değişse de notu kimin yazdığı korunur)
        var author = await db.Advisors.AsNoTracking()
            .Where(a => a.Id == advisorId)
            .Select(a => new { a.Title, a.FirstName, a.LastName })
            .SingleAsync(cancellationToken);
        var note = new MeetingNote
        {
            StudentId = studentId,
            AdvisorId = advisorId,
            AuthorTitle = author.Title,
            AuthorFullName = $"{author.FirstName} {author.LastName}",
            Summary = "",
            CreatedAt = clock.UtcNow
        };
        Apply(note, request);
        db.MeetingNotes.Add(note);
        ApplyAlertSelection(note, linked, selected, note.CreatedAt);
        await db.SaveChangesAsync(cancellationToken);

        return await LoadItemAsync(note.Id, cancellationToken);
    }

    public async Task<ServiceResult<MeetingNoteItem>> UpdateAsync(
        int noteId, MeetingNoteRequest request, CancellationToken cancellationToken = default)
    {
        var (note, failure) = await FindOwnNoteAsync<MeetingNoteItem>(noteId, "düzenleyebilirsiniz", cancellationToken);
        if (failure is not null)
        {
            return failure;
        }
        if (MeetingNoteRules.Validate(request, Today(), note!.MeetingDate) is { } error)
        {
            return Fail<MeetingNoteItem>(ServiceError.Validation, error);
        }
        var (linked, selected, alertError) = await LoadAlertSelectionAsync(note.StudentId, request.DiscussedAlertIds, note.Id, cancellationToken);
        if (alertError is not null)
        {
            return Fail<MeetingNoteItem>(ServiceError.Validation, alertError);
        }

        Apply(note, request);
        note.UpdatedAt = clock.UtcNow;
        ApplyAlertSelection(note, linked, selected, note.UpdatedAt.Value);
        await db.SaveChangesAsync(cancellationToken);

        return await LoadItemAsync(note.Id, cancellationToken);
    }

    public async Task<ServiceResult<bool>> DeleteAsync(int noteId, CancellationToken cancellationToken = default)
    {
        var (note, failure) = await FindOwnNoteAsync<bool>(noteId, "silebilirsiniz", cancellationToken);
        if (failure is not null)
        {
            return failure;
        }
        if (!MeetingNoteRules.IsWithinDeleteWindow(note!.CreatedAt, clock.UtcNow))
        {
            return Fail<bool>(ServiceError.Forbidden,
                "Not yalnızca oluşturulduktan sonraki 24 saat içinde silinebilir; bu notu düzenleyebilirsiniz.");
        }

        // Bu görüşmede ele alınan uyarılar yeniden "açık" olur (görüşme kaydı artık yok)
        var linked = await db.Alerts.Where(a => a.DiscussedInMeetingNoteId == note.Id).ToListAsync(cancellationToken);
        ApplyAlertSelection(note, linked, selected: [], clock.UtcNow);

        // Silme kaydı (danışman, zaman, not Id, öğrenci Id) audit interceptor tarafından yazılır; içerik yazılmaz
        db.MeetingNotes.Remove(note);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<bool>.Ok(true);
    }

    /// <summary>Notu bulur ve düzenleme/silme yetkisini denetler: öğrenciye erişim + notun yazarı olmak.</summary>
    private async Task<(MeetingNote? Note, ServiceResult<T>? Failure)> FindOwnNoteAsync<T>(
        int noteId, string verb, CancellationToken cancellationToken)
    {
        if (!currentUser.IsInRole(Roles.Advisor) || currentUser.AdvisorId is not { } advisorId)
        {
            return (null, Fail<T>(ServiceError.Forbidden, $"Görüşme notlarını yalnızca danışmanlar {verb}."));
        }

        var note = await db.MeetingNotes.SingleOrDefaultAsync(n => n.Id == noteId, cancellationToken);
        if (note is null)
        {
            return (null, Fail<T>(ServiceError.NotFound, "Görüşme notu bulunamadı."));
        }

        // Danışman değişince eski danışman öğrenciye erişimini kaybeder, dolayısıyla kendi notunu da değiştiremez
        var denied = await CheckStudentAccessAsync<T>(note.StudentId, cancellationToken);
        if (denied is not null)
        {
            return (null, denied);
        }
        if (note.AdvisorId != advisorId)
        {
            return (null, Fail<T>(ServiceError.Forbidden, $"Yalnızca kendi yazdığınız notları {verb}."));
        }
        return (note, null);
    }

    private static void Apply(MeetingNote note, MeetingNoteRequest request)
    {
        note.MeetingDate = request.MeetingDate;
        note.MeetingType = request.MeetingType;
        note.Topic = request.Topic;
        note.TopicTitle = MeetingNoteRules.TopicTitleFor(request.Topic, request.TopicTitle);
        note.Summary = request.Summary.Trim();
        note.Decision = MeetingNoteRules.Normalize(request.Decision);
        note.NextStep = MeetingNoteRules.Normalize(request.NextStep);
        note.IsSharedWithStudent = request.IsSharedWithStudent;
        note.RequiresFollowUp = request.RequiresFollowUp;
        note.FollowUpReason = request.RequiresFollowUp ? MeetingNoteRules.Normalize(request.FollowUpReason) : null;
        note.NextMeetingDate = request.RequiresFollowUp ? request.NextMeetingDate : null;
    }

    private async Task<ServiceResult<MeetingNoteItem>> LoadItemAsync(int noteId, CancellationToken cancellationToken)
    {
        var note = await db.MeetingNotes.AsNoTracking().SingleAsync(n => n.Id == noteId, cancellationToken);
        var activeAdvisorId = await ActiveAdvisorIdAsync(note.StudentId, cancellationToken);
        var discussed = await DiscussedAlertIdsAsync([note.Id], cancellationToken);
        return ServiceResult<MeetingNoteItem>.Ok(ToItem(note, activeAdvisorId, discussed));
    }

    private MeetingNoteItem ToItem(MeetingNote n, int? activeAdvisorId, ILookup<int, int> discussedAlerts)
    {
        var canEdit = currentUser.IsInRole(Roles.Advisor) && n.AdvisorId == currentUser.AdvisorId;
        return new MeetingNoteItem(
            n.Id,
            n.StudentId,
            n.MeetingDate,
            n.MeetingType,
            n.Topic,
            n.Summary,
            n.Decision,
            n.NextStep,
            n.IsSharedWithStudent,
            n.RequiresFollowUp,
            n.FollowUpReason,
            n.NextMeetingDate,
            MeetingNote.FormatAuthor(n.AuthorTitle, n.AuthorFullName),
            n.AdvisorId != activeAdvisorId,
            n.CreatedAt,
            n.UpdatedAt,
            canEdit,
            canEdit && MeetingNoteRules.IsWithinDeleteWindow(n.CreatedAt, clock.UtcNow),
            discussedAlerts[n.Id].ToList(),
            n.TopicTitle);
    }

    /// <summary>
    /// Nota bağlanacak uyarıları yükler ve denetler: hepsi bu öğrencinin olmalı; yeni seçilenler kapanmamış ve başka bir
    /// görüşmede ele alınmamış olmalı. Linked: notun şu an bağlı olduğu uyarılar (düzenlemede).
    /// </summary>
    private async Task<(List<Alert> Linked, List<Alert> Selected, string? Error)> LoadAlertSelectionAsync(
        int studentId, IReadOnlyList<int>? alertIds, int? noteId, CancellationToken cancellationToken)
    {
        var requested = (alertIds ?? []).Distinct().ToList();
        var linked = noteId is null
            ? []
            : await db.Alerts.Where(a => a.DiscussedInMeetingNoteId == noteId).ToListAsync(cancellationToken);
        var selected = requested.Count == 0
            ? []
            : await db.Alerts.Where(a => requested.Contains(a.Id)).ToListAsync(cancellationToken);

        var valid = selected.Count == requested.Count && selected.All(a =>
            a.StudentId == studentId && (linked.Contains(a) || (a.ResolvedAt == null && a.DiscussedAt == null)));
        return valid
            ? (linked, selected, null)
            : (linked, selected, "Seçilen uyarılardan bazıları bu öğrenciye ait değil, kapanmış veya başka bir görüşmede ele alınmış.");
    }

    /// <summary>Seçimden çıkarılan uyarılar yeniden açılır, yeni seçilenler bu nota bağlanıp "görüşüldü" olur.</summary>
    private static void ApplyAlertSelection(MeetingNote note, List<Alert> linked, List<Alert> selected, DateTime nowUtc)
    {
        foreach (var alert in linked.Where(a => !selected.Contains(a)))
        {
            alert.DiscussedAt = null;
            alert.DiscussedInMeetingNoteId = null;
            alert.DiscussedInMeetingNote = null;
        }
        foreach (var alert in selected.Where(a => !linked.Contains(a)))
        {
            alert.DiscussedAt = nowUtc;
            alert.DiscussedInMeetingNote = note;
        }
    }

    private async Task<ILookup<int, int>> DiscussedAlertIdsAsync(IReadOnlyList<int> noteIds, CancellationToken cancellationToken) =>
        noteIds.Count == 0
            ? Array.Empty<int>().ToLookup(id => id)
            : (await db.Alerts.AsNoTracking()
                .Where(a => a.DiscussedInMeetingNoteId != null && noteIds.Contains(a.DiscussedInMeetingNoteId.Value))
                .Select(a => new { NoteId = a.DiscussedInMeetingNoteId!.Value, a.Id })
                .ToListAsync(cancellationToken))
            .ToLookup(x => x.NoteId, x => x.Id);

    private Task<int?> ActiveAdvisorIdAsync(int studentId, CancellationToken cancellationToken) =>
        db.AdvisorAssignments.AsNoTracking()
            .Where(a => a.StudentId == studentId && a.EndDate == null)
            .Select(a => (int?)a.AdvisorId)
            .SingleOrDefaultAsync(cancellationToken);

    private async Task<ServiceResult<T>?> CheckStudentAccessAsync<T>(int studentId, CancellationToken cancellationToken) =>
        await accessPolicy.CheckDetailAccessAsync(studentId, cancellationToken) switch
        {
            StudentAccessResult.NotFound => Fail<T>(ServiceError.NotFound, "Öğrenci bulunamadı."),
            StudentAccessResult.Forbidden => Fail<T>(ServiceError.Forbidden, "Bu öğrencinin görüşme notlarına erişim yetkiniz yok."),
            _ => null
        };

    /// <summary>Uygulamanın saat dilimine (Türkiye) göre bugün; tek saat noktası IAppClock.</summary>
    private DateOnly Today() => clock.Today;

    private static ServiceResult<T> Fail<T>(ServiceError error, string message) => ServiceResult<T>.Fail(error, message);
}
