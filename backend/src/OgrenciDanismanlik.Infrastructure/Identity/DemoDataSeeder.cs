using OgrenciDanismanlik.Infrastructure.Obis.Fake;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OgrenciDanismanlik.Application.Appointments;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Documents;
using OgrenciDanismanlik.Infrastructure.Persistence;

namespace OgrenciDanismanlik.Infrastructure.Identity;

/// <summary>
/// YALNIZCA GELİŞTİRME İÇİN: sahte OBİS verisinin üzerine demo danışmanlık kayıtları (görüşme notu, randevu, belge,
/// bildirim, müfredat) ekler. "DemoUsers:Enabled" yalnızca appsettings.Development.json'da açıktır.
/// Kullanıcı hesabı AÇMAZ: hesaplar ilk girişte, OBİS'te doğrulanan kurumsal e-postayla otomatik oluşur (şifre tutulmaz).
/// </summary>
public static class DemoDataSeeder
{
    public static async Task SeedDemoDataIfEnabledAsync(this IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        if (!configuration.GetValue<bool>("DemoUsers:Enabled"))
        {
            return;
        }

        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if ((await db.Database.GetPendingMigrationsAsync()).Any())
        {
            return;
        }

        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(DemoDataSeeder));
        var notes = await DemoMeetingNoteSeeder.SeedAsync(db, scope.ServiceProvider.GetRequiredService<IAppClock>());
        if (notes > 0)
        {
            logger.LogInformation("{Count} demo görüşme notu eklendi.", notes);
        }

        var appointments = await DemoAppointmentSeeder.SeedAsync(db, scope.ServiceProvider.GetRequiredService<IAppClock>(),
            scope.ServiceProvider.GetRequiredService<IOptions<AppointmentOptions>>().Value.SlotMinutes);
        if (appointments > 0)
        {
            logger.LogInformation("{Count} demo randevu ve danışman müsaitliği eklendi.", appointments);
        }

        var documents = await DemoDocumentSeeder.SeedAsync(db, scope.ServiceProvider.GetRequiredService<IDocumentStorage>(),
            scope.ServiceProvider.GetRequiredService<IAppClock>());
        if (documents > 0)
        {
            logger.LogInformation("{Count} demo belge eklendi.", documents);
        }

        var notifications = await DemoNotificationSeeder.SeedAsync(db, scope.ServiceProvider.GetRequiredService<IAppClock>());
        if (notifications > 0)
        {
            logger.LogInformation("{Count} demo bildirim eklendi.", notifications);
        }

        var curriculumCourses = await DemoCurriculumSeeder.SeedAsync(db, scope.ServiceProvider.GetRequiredService<TimeProvider>());
        if (curriculumCourses > 0)
        {
            logger.LogInformation("Demo müfredat yüklendi: {Count} ders.", curriculumCourses);
        }
    }
}
