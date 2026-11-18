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
    Task<ServiceResult<MeetingNoteItem>> CreateAsync(int studentId, MeetingNoteRequest request, CancellationToken cancellationToken = default);
    Task<ServiceResult<MeetingNoteItem>> UpdateAsync(int noteId, MeetingNoteRequest request, CancellationToken cancellationToken = default);
    Task<ServiceResult<bool>> DeleteAsync(int noteId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Görüşme notları (rapor F6). Yetki kuralları:
/// - Öğrenciye erişim her zaman IStudentAccessPolicy'den geçer (öğrenci → kendisi, danışman → aktif atanmış öğrencileri).
/// - Öğrenci yalnızca kendisiyle paylaşılan notları görür; takip bilgileri gizlenir.
/// - Aktif danışman, önceki danışmanların notları dahil tüm geçmişi görür.
/// - Notu yalnızca yazan danışman, öğrencinin hâlâ aktif danışmanıysa düzenler; silme ayrıca ilk 24 saatle sınırlıdır.
/// </summary>
public class MeetingNoteService(
    IApplicationDbContext db,
    IStudentAccessPolicy accessPolicy,
    ICurrentUser currentUser,
    IAuditLogger audit,
    TimeProvider time) : IMeetingNoteService
{
    private const int MaxPageSize = 50;

    public async Task<ServiceResult<MeetingNoteList>> ListAsync(
        int studentId, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var denied = await CheckStudentAccessAsync<MeetingNoteList>(studentId, cancellationToken);
        if (denied is not null)
        {
            return denied;
        }

        var isStudent = currentUser.IsInRole(Roles.Student);
        var notes = db.MeetingNotes.AsNoTracking().Where(n => n.StudentId == studentId);
        if (isStudent)
        {
            notes = notes.Where(n => n.IsSharedWithStudent);
        }

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);
        var totalCount = await notes.CountAsync(cancellationToken);
        var entities = await notes
            .Include(n => n.Advisor)
            .OrderByDescending(n => n.MeetingDate).ThenByDescending(n => n.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var activeAdvisorId = await ActiveAdvisorIdAsync(studentId, cancellationToken);
        var items = entities.Select(n => ToItem(n, activeAdvisorId, hideFollowUp: isStudent)).ToList();

        await audit.LogAsync(AuditActions.StudentViewed, currentUser.UserId, nameof(Student), studentId.ToString(),
            details: "Görüşme notları", cancellationToken: cancellationToken);

        // Erişim kontrolünden geçen danışman zaten aktif danışmandır
        var canCreate = currentUser.IsInRole(Roles.Advisor);
        return ServiceResult<MeetingNoteList>.Ok(new MeetingNoteList(items, totalCount, page, pageSize, canCreate));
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

        var note = new MeetingNote
        {
            StudentId = studentId,
            AdvisorId = advisorId,
            Summary = "",
            CreatedAt = time.GetUtcNow().UtcDateTime
        };
        Apply(note, request);
        db.MeetingNotes.Add(note);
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

        Apply(note, request);
        note.UpdatedAt = time.GetUtcNow().UtcDateTime;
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
        if (!MeetingNoteRules.IsWithinDeleteWindow(note!.CreatedAt, time.GetUtcNow().UtcDateTime))
        {
            return Fail<bool>(ServiceError.Forbidden,
                "Not yalnızca oluşturulduktan sonraki 24 saat içinde silinebilir; bu notu düzenleyebilirsiniz.");
        }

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
        note.Summary = request.Summary.Trim();
        note.Decision = MeetingNoteRules.Normalize(request.Decision);
        note.NextStep = MeetingNoteRules.Normalize(request.NextStep);
        note.IsSharedWithStudent = request.IsSharedWithStudent;
        note.RequiresFollowUp = request.RequiresFollowUp;
        note.NextMeetingDate = request.RequiresFollowUp ? request.NextMeetingDate : null;
    }

    private async Task<ServiceResult<MeetingNoteItem>> LoadItemAsync(int noteId, CancellationToken cancellationToken)
    {
        var note = await db.MeetingNotes.AsNoTracking().Include(n => n.Advisor).SingleAsync(n => n.Id == noteId, cancellationToken);
        var activeAdvisorId = await ActiveAdvisorIdAsync(note.StudentId, cancellationToken);
        return ServiceResult<MeetingNoteItem>.Ok(ToItem(note, activeAdvisorId, hideFollowUp: false));
    }

    private MeetingNoteItem ToItem(MeetingNote n, int? activeAdvisorId, bool hideFollowUp)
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
            !hideFollowUp && n.RequiresFollowUp,
            hideFollowUp ? null : n.NextMeetingDate,
            $"{n.Advisor.Title} {n.Advisor.FirstName} {n.Advisor.LastName}",
            n.AdvisorId != activeAdvisorId,
            n.CreatedAt,
            n.UpdatedAt,
            canEdit,
            canEdit && MeetingNoteRules.IsWithinDeleteWindow(n.CreatedAt, time.GetUtcNow().UtcDateTime));
    }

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

    /// <summary>Türkiye saatine göre bugün (sunucu yerel saati; TermCalendar ile aynı yaklaşım).</summary>
    private DateOnly Today() => DateOnly.FromDateTime(time.GetLocalNow().DateTime);

    private static ServiceResult<T> Fail<T>(ServiceError error, string message) => ServiceResult<T>.Fail(error, message);
}
