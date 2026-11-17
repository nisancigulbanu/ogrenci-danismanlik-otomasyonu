using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace OgrenciDanismanlik.Infrastructure.Persistence;

/// <summary>/health isteğinde veritabanına bağlanılabildiğini kontrol eder.</summary>
public class DatabaseHealthCheck(AppDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        return await db.Database.CanConnectAsync(cancellationToken)
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy("Veritabanına bağlanılamadı.");
    }
}
