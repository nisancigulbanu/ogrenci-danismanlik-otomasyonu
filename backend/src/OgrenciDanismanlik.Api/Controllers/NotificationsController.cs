using Microsoft.AspNetCore.Mvc;
using OgrenciDanismanlik.Application.Notifications;

namespace OgrenciDanismanlik.Api.Controllers;

/// <summary>
/// Sistem içi bildirimler (rapor F12). Giriş yapmış her rol çağırabilir; kullanıcı yalnız kendi bildirimlerini görür
/// (NotificationService). Web okunmamış sayısını periyodik olarak sorar.
/// </summary>
public class NotificationsController(INotificationService notifications) : ApiControllerBase
{
    /// <summary>Bildirimler, en son güncellenen önce.</summary>
    [HttpGet("api/notifications")]
    public async Task<ActionResult<NotificationList>> List(
        CancellationToken cancellationToken,
        [FromQuery] bool unreadOnly = false,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20) =>
        Ok(await notifications.ListAsync(unreadOnly, page, pageSize, cancellationToken));

    /// <summary>Okunmamış sayısı ve (danışmanda) menü rozetleri için bekleyen randevu talebi / belge sayıları.</summary>
    [HttpGet("api/notifications/summary")]
    public async Task<ActionResult<NotificationSummary>> Summary(CancellationToken cancellationToken) =>
        Ok(await notifications.GetSummaryAsync(cancellationToken));

    [HttpPost("api/notifications/{id:int}/read")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<ActionResult> MarkRead(int id, CancellationToken cancellationToken) =>
        FromNoContentResult(await notifications.MarkReadAsync(id, cancellationToken));

    [HttpPost("api/notifications/read-all")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<ActionResult> MarkAllRead(CancellationToken cancellationToken)
    {
        await notifications.MarkAllReadAsync(cancellationToken);
        return NoContent();
    }
}
