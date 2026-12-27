using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace OgrenciDanismanlik.Infrastructure.Persistence;

/// <summary>"Database" ayarları. İkisi de yalnızca geliştirme içindir; üretimde boş / kapalı kalır.</summary>
public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    /// <summary>
    /// Doluysa bağlantı dizesindeki veritabanı adının yerine geçer. Sunucu ve şifre her geliştiricinin kendi
    /// user-secrets'ındadır; veri kaynağı değişince herkesin temiz bir veritabanıyla başlaması için ad buradan verilir.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>Açılışta veritabanını oluşturur ve bekleyen migration'ları uygular.</summary>
    public bool MigrateOnStartup { get; set; }

    public string Resolve(string connectionString) => string.IsNullOrWhiteSpace(Name)
        ? connectionString
        : new SqlConnectionStringBuilder(connectionString) { InitialCatalog = Name.Trim() }.ConnectionString;
}

public static class DatabaseStartup
{
    /// <summary>"Database:MigrateOnStartup" açıksa tabloları kurar; ilk açılışta ayrıca komut çalıştırmak gerekmez.</summary>
    public static async Task MigrateDatabaseOnStartupAsync(this IServiceProvider services)
    {
        using var scope = services.CreateScope();
        if (!scope.ServiceProvider.GetRequiredService<IOptions<DatabaseOptions>>().Value.MigrateOnStartup)
        {
            return;
        }
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(DatabaseStartup));
        logger.LogInformation("Veritabanı hazırlanıyor: {Database}", db.Database.GetDbConnection().Database);
        await db.Database.MigrateAsync();
    }
}
