using Microsoft.AspNetCore.Http;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.Auth;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Infrastructure.Persistence;

namespace OgrenciDanismanlik.Infrastructure.Auditing;

public class AuditLogger(AppDbContext db, IHttpContextAccessor httpContextAccessor, TimeProvider time) : IAuditLogger
{
    public async Task LogAsync(
        string action,
        string? userId = null,
        string? entityType = null,
        string? entityId = null,
        string? details = null,
        CancellationToken cancellationToken = default)
    {
        var httpContext = httpContextAccessor.HttpContext;

        db.AuditLogs.Add(new AuditLog
        {
            OccurredAt = time.GetUtcNow().UtcDateTime,
            UserId = userId ?? httpContext?.User.FindFirst(AppClaimTypes.UserId)?.Value,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            IpAddress = httpContext?.Connection.RemoteIpAddress?.ToString(),
            Details = details is { Length: > 2000 } ? details[..2000] : details
        });
        await db.SaveChangesAsync(cancellationToken);
    }
}
