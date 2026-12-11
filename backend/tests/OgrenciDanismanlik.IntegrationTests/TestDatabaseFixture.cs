using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using OgrenciDanismanlik.Infrastructure.Persistence;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>
/// Docker'daki SQL Server üzerinde ayrı bir test veritabanı (OgrenciDanismanlik_Test) kullanır;
/// geliştirme veritabanına dokunmaz. Sunucu bilgisi API'nin user-secrets ayarından
/// (veya ConnectionStrings__Default ortam değişkeninden) alınır.
/// </summary>
public class TestDatabaseFixture : IAsyncLifetime
{
    public const string TestDatabaseName = "OgrenciDanismanlik_Test";

    public string ConnectionString { get; } = BuildConnectionString();

    /// <summary>Test veritabanına bağlı API; tüm testler aynı örneği paylaşır.</summary>
    public ApiFactory Factory { get; private set; } = null!;

    public AppDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(ConnectionString).Options);

    public async Task InitializeAsync()
    {
        await using (var db = CreateContext())
        {
            await db.Database.EnsureDeletedAsync();
            await db.Database.MigrateAsync();
        }
        Factory = new ApiFactory(ConnectionString);
    }

    public async Task DisposeAsync() => await Factory.DisposeAsync();

    /// <summary>Her testin temiz bir veritabanıyla başlaması için tabloları boşaltır (FK sırasına göre). Roller migration'dan geldiği için kalır.</summary>
    public async Task ResetAsync()
    {
        Factory.Emails.Reset();
        await using var db = CreateContext();
        await db.ConsentRecords.ExecuteDeleteAsync();
        await db.RefreshTokens.ExecuteDeleteAsync();
        await db.UserRoles.ExecuteDeleteAsync();
        await db.Users.ExecuteDeleteAsync();
        await db.Notifications.ExecuteDeleteAsync();
        await db.EmailMessages.ExecuteDeleteAsync();
        await db.EmailBatches.ExecuteDeleteAsync();
        await db.EmailTemplates.ExecuteDeleteAsync();
        // Düzeltilmiş sürümler önceki belgeye bağlıdır; önce onlar silinir
        await db.Documents.Where(d => d.ReplacesDocumentId != null).ExecuteDeleteAsync();
        await db.Documents.ExecuteDeleteAsync();
        await db.DocumentCategoryStudents.ExecuteDeleteAsync();
        await db.DocumentCategories.ExecuteDeleteAsync();
        await db.Appointments.ExecuteDeleteAsync();
        await db.AdvisorAvailabilities.ExecuteDeleteAsync();
        await db.Alerts.ExecuteDeleteAsync();
        await db.MeetingNotes.ExecuteDeleteAsync();
        await db.AdvisorAssignments.ExecuteDeleteAsync();
        await db.StudentTermResults.ExecuteDeleteAsync();
        await db.StudentInfoForms.ExecuteDeleteAsync();
        await db.StudentScholarships.ExecuteDeleteAsync();
        await db.StudentPhotos.ExecuteDeleteAsync();
        await db.Students.ExecuteDeleteAsync();
        // Bölüm başkanı bir danışmana bağlıdır; danışmanlar silinmeden önce bağ kaldırılır
        await db.Departments.ExecuteUpdateAsync(u => u.SetProperty(d => d.HeadAdvisorId, (int?)null));
        await db.Advisors.ExecuteDeleteAsync();
        await db.DepartmentSettings.ExecuteDeleteAsync();
        await db.ScholarshipScoringSettings.ExecuteDeleteAsync();
        await db.Departments.ExecuteDeleteAsync();
        await db.Terms.ExecuteDeleteAsync();
        await db.AuditLogs.ExecuteDeleteAsync();
        await db.SyncRuns.ExecuteDeleteAsync();
        await db.ObisConnectionSettings.ExecuteDeleteAsync();
    }

    private static string BuildConnectionString()
    {
        var configuration = new ConfigurationBuilder()
            .AddUserSecrets<Program>()
            .AddEnvironmentVariables()
            .Build();

        var baseConnection = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Testler için ConnectionStrings:Default bulunamadı (user-secrets'ı ayarlayın).");

        return new SqlConnectionStringBuilder(baseConnection) { InitialCatalog = TestDatabaseName }.ConnectionString;
    }
}

/// <summary>Veritabanı kullanan test sınıfları bu koleksiyonda toplanır: veritabanı bir kez hazırlanır, testler sırayla çalışır.</summary>
[CollectionDefinition(Name)]
public class DatabaseCollection : ICollectionFixture<TestDatabaseFixture>
{
    public const string Name = "Database";
}
