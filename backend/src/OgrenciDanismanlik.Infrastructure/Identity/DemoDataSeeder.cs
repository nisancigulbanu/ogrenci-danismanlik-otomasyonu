using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OgrenciDanismanlik.Application.Appointments;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Documents;
using OgrenciDanismanlik.Infrastructure.Persistence;

namespace OgrenciDanismanlik.Infrastructure.Identity;

/// <summary>
/// YALNIZCA GELİŞTİRME İÇİN: OBİS'ten gelen öğrencilerin üzerine örnek danışmanlık kayıtları (görüşme notu, randevu, belge,
/// bildirim) ekler. "DemoUsers:Enabled" yalnızca appsettings.Development.json'da açıktır; canlıda çalışmaz.
/// Kişiler kodda sabit değildir (<see cref="DemoPeople"/>): okulun test servisinde de "yedek" kaynağında da çalışır.
/// Kullanıcı hesabı AÇMAZ: hesaplar ilk girişte, OBİS'te doğrulanan kurumsal e-postayla otomatik oluşur (şifre tutulmaz).
/// </summary>
public static class DemoDataSeeder
{
    public static async Task SeedDemoDataIfEnabledAsync(this IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var options = scope.ServiceProvider.GetRequiredService<IOptions<DemoOptions>>().Value;
        if (!options.Enabled)
        {
            return;
        }

        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if ((await db.Database.GetPendingMigrationsAsync()).Any())
        {
            return;
        }

        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(DemoDataSeeder));
        var clock = scope.ServiceProvider.GetRequiredService<IAppClock>();
        var advisors = await DemoPeople.LoadAsync(db, options);

        var notes = await DemoMeetingNoteSeeder.SeedAsync(db, clock, advisors);
        if (notes > 0)
        {
            logger.LogInformation("{Count} demo görüşme notu eklendi.", notes);
        }

        var appointments = await DemoAppointmentSeeder.SeedAsync(db, clock,
            scope.ServiceProvider.GetRequiredService<IOptions<AppointmentOptions>>().Value.SlotMinutes, advisors);
        if (appointments > 0)
        {
            logger.LogInformation("{Count} demo randevu ve danışman müsaitliği eklendi.", appointments);
        }

        var documents = await DemoDocumentSeeder.SeedAsync(db, scope.ServiceProvider.GetRequiredService<IDocumentStorage>(),
            clock, advisors);
        if (documents > 0)
        {
            logger.LogInformation("{Count} demo belge eklendi.", documents);
        }

        var notifications = await DemoNotificationSeeder.SeedAsync(db, clock, advisors);
        if (notifications > 0)
        {
            logger.LogInformation("{Count} demo bildirim eklendi.", notifications);
        }
    }
}
