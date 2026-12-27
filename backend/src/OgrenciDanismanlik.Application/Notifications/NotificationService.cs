using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Appointments;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Students;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Notifications;

public sealed record NotificationItem(
    int Id,
    NotificationType Type,
    string Title,
    string Body,
    string Link,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    bool IsRead);

public sealed record NotificationList(IReadOnlyList<NotificationItem> Items, int TotalCount, int Page, int PageSize, int UnreadCount);

/// <summary>Zil rozeti ve menü rozetleri. Bekleyen sayılar yalnız danışmanda dolu ve canlı hesaplanır.</summary>
public sealed record NotificationSummary(int UnreadCount, int PendingAppointmentCount, int PendingDocumentCount);

public interface INotificationService
{
    Task<NotificationList> ListAsync(bool unreadOnly, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<NotificationSummary> GetSummaryAsync(CancellationToken cancellationToken = default);
    Task<ServiceResult<bool>> MarkReadAsync(int id, CancellationToken cancellationToken = default);
    Task MarkAllReadAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Kullanıcının bildirimleri. Öğrenci yalnız kendisine, danışman yalnız kendisine gelenleri görür. Danışmanın listesinde,
/// artık kendisine atanmamış öğrenciyle ilgili bildirimler gizlenir (en az yetki). Bölüm başkanı görünümünde
/// yalnızca rol kutusu (senkronizasyon hatası) görünür; sistem yöneticisi boş liste alır.
/// </summary>
public class NotificationService(
    IApplicationDbContext db,
    IStudentAccessPolicy accessPolicy,
    ICurrentUser currentUser,
    IAppClock clock) : INotificationService
{
    private const int MaxPageSize = 50;

    public async Task<NotificationList> ListAsync(bool unreadOnly, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var mine = Mine().AsNoTracking();
        var query = unreadOnly ? mine.Where(n => n.ReadAt == null) : mine;

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);
        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(n => n.UpdatedAt).ThenByDescending(n => n.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(n => new NotificationItem(n.Id, n.Type, n.Title, n.Body, n.Link, n.CreatedAt, n.UpdatedAt, n.ReadAt != null))
            .ToListAsync(cancellationToken);
        var unread = await mine.CountAsync(n => n.ReadAt == null, cancellationToken);
        return new NotificationList(items, total, page, pageSize, unread);
    }

    public async Task<NotificationSummary> GetSummaryAsync(CancellationToken cancellationToken = default)
    {
        var unread = await Mine().CountAsync(n => n.ReadAt == null, cancellationToken);
        if (!currentUser.IsInRole(Roles.Advisor) || currentUser.AdvisorId is not { } advisorId)
        {
            return new NotificationSummary(unread, 0, 0);
        }

        // Menü rozetleri: panelle aynı kural (aktif öğrenciler, süresi dolmamış bekleyen talepler)
        var students = accessPolicy.VisibleStudents().Where(s => s.IsActive).Select(s => s.Id);
        var pendingAppointments = await db.Appointments
            .Where(a => a.AdvisorId == advisorId && a.Status == AppointmentStatus.Pending && students.Contains(a.StudentId))
            .Where(AppointmentQueries.NotStarted(clock.LocalNow))
            .CountAsync(cancellationToken);
        var pendingDocuments = await db.Documents
            .CountAsync(d => d.Status == DocumentStatus.Pending && students.Contains(d.StudentId), cancellationToken);
        return new NotificationSummary(unread, pendingAppointments, pendingDocuments);
    }

    public async Task<ServiceResult<bool>> MarkReadAsync(int id, CancellationToken cancellationToken = default)
    {
        // Başkasının bildirimi "bulunamadı" döner; varlığı sızdırılmaz
        var notification = await Mine().SingleOrDefaultAsync(n => n.Id == id, cancellationToken);
        if (notification is null)
        {
            return ServiceResult<bool>.Fail(ServiceError.NotFound, "Bildirim bulunamadı.");
        }
        notification.ReadAt ??= clock.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<bool>.Ok(true);
    }

    public Task MarkAllReadAsync(CancellationToken cancellationToken = default)
    {
        var now = clock.UtcNow;
        return Mine().Where(n => n.ReadAt == null).ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAt, now), cancellationToken);
    }

    /// <summary>Kullanıcının görebileceği bildirimler.</summary>
    private IQueryable<Notification> Mine()
    {
        if (currentUser.IsInRole(Roles.Student) && currentUser.StudentId is { } studentId)
        {
            return db.Notifications.Where(n => n.RecipientStudentId == studentId);
        }
        if (currentUser.IsInRole(Roles.Advisor) && currentUser.AdvisorId is { } advisorId)
        {
            var visible = accessPolicy.VisibleStudents();
            return db.Notifications.Where(n => n.RecipientAdvisorId == advisorId
                && (n.RelatedStudentId == null || visible.Any(s => s.Id == n.RelatedStudentId)));
        }
        if (currentUser.IsInRole(Roles.DepartmentAdmin))
        {
            // Rol kutusu: bölüm başkanı görünümünde görülür (ör. senkronizasyon hatası); danışman görünümünde kişisel bildirimler
            return db.Notifications.Where(n => n.RecipientRole == Roles.DepartmentAdmin);
        }
        return db.Notifications.Where(_ => false);
    }
}
