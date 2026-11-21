using OgrenciDanismanlik.Infrastructure.Obis.Fake;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OgrenciDanismanlik.Application.Appointments;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Documents;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Infrastructure.Persistence;

namespace OgrenciDanismanlik.Infrastructure.Identity;

/// <summary>
/// YALNIZCA GELÄ°ÅžTÄ°RME Ä°Ã‡Ä°N: sahte Ã¶ÄŸrenci ve danÄ±ÅŸmanlara, ayrÄ±ca iki yÃ¶neticiye ortak ÅŸifreli demo hesap aÃ§ar.
/// "DemoUsers:Enabled" yalnÄ±zca appsettings.Development.json'da aÃ§Ä±ktÄ±r.
/// GerÃ§ek hesaplarÄ±n nasÄ±l aÃ§Ä±lacaÄŸÄ± Bilgi Ä°ÅŸlem ile kurumsal giriÅŸ (SSO) netleÅŸince belirlenecek.
/// </summary>
public static class DemoUserSeeder
{
    public const string DepartmentAdminUserName = "bolum.admin";
    public const string SystemAdminUserName = "sistem.admin";

    public static async Task SeedDemoUsersIfEnabledAsync(this IServiceProvider services)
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

        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(DemoUserSeeder));
        var password = configuration["DemoUsers:Password"]
            ?? throw new InvalidOperationException("DemoUsers:Password tanÄ±mlÄ± deÄŸil.");

        // YÃ¼zlerce hesap iÃ§in ÅŸifreyi tek tek hash'lemek yavaÅŸ olduÄŸundan aynÄ± hash kullanÄ±lÄ±r (yalnÄ±zca demo)
        var passwordHash = userManager.PasswordHasher.HashPassword(new AppUser { DisplayName = "" }, password);
        var roleIds = await db.Roles.ToDictionaryAsync(r => r.Name!, r => r.Id);
        var existingUserNames = (await db.Users.Select(u => u.UserName!).ToListAsync()).ToHashSet();
        var linkedStudentIds = (await db.Users.Where(u => u.StudentId != null).Select(u => u.StudentId!.Value).ToListAsync()).ToHashSet();
        var linkedAdvisorIds = (await db.Users.Where(u => u.AdvisorId != null).Select(u => u.AdvisorId!.Value).ToListAsync()).ToHashSet();

        var created = 0;
        void Add(AppUser user, string role)
        {
            if (!existingUserNames.Add(user.UserName!))
            {
                return;
            }
            user.NormalizedUserName = userManager.NormalizeName(user.UserName);
            user.NormalizedEmail = userManager.NormalizeEmail(user.Email);
            user.EmailConfirmed = true;
            user.PasswordHash = passwordHash;
            user.SecurityStamp = Guid.NewGuid().ToString("N");
            user.LockoutEnabled = true;
            db.Users.Add(user);
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = user.Id, RoleId = roleIds[role] });
            created++;
        }

        var advisors = await db.Advisors.Where(a => !linkedAdvisorIds.Contains(a.Id)).ToListAsync();
        foreach (var advisor in advisors)
        {
            Add(new AppUser
            {
                UserName = advisor.Email.Split('@')[0], Email = advisor.Email,
                DisplayName = $"{advisor.Title} {advisor.FirstName} {advisor.LastName}", AdvisorId = advisor.Id
            }, Roles.Advisor);
        }

        var students = await db.Students.Where(s => !linkedStudentIds.Contains(s.Id)).ToListAsync();
        foreach (var student in students)
        {
            Add(new AppUser
            {
                UserName = student.StudentNumber, Email = student.Email,
                DisplayName = $"{student.FirstName} {student.LastName}", StudentId = student.Id
            }, Roles.Student);
        }

        var departmentId = await db.Departments.OrderBy(d => d.Id).Select(d => (int?)d.Id).FirstOrDefaultAsync();
        Add(new AppUser
            {
                UserName = DepartmentAdminUserName, Email = "bolum.admin@ornek.edu.tr", DisplayName = "BÃ¶lÃ¼m Yetkilisi",
                DepartmentId = departmentId
            },
            Roles.DepartmentAdmin);

        // BÃ¶lÃ¼m bilgisi eklenmeden Ã¶nce oluÅŸturulmuÅŸ demo hesabÄ± gÃ¼ncelle
        var existingDepartmentAdmin = await db.Users.SingleOrDefaultAsync(u => u.UserName == DepartmentAdminUserName);
        if (existingDepartmentAdmin is { DepartmentId: null } && departmentId is not null)
        {
            existingDepartmentAdmin.DepartmentId = departmentId;
            created++;
        }
        Add(new AppUser { UserName = SystemAdminUserName, Email = "sistem.admin@ornek.edu.tr", DisplayName = "Sistem YÃ¶neticisi" },
            Roles.SystemAdmin);

        if (created > 0)
        {
            await db.SaveChangesAsync();
            logger.LogInformation("{Count} demo hesap oluÅŸturuldu/gÃ¼ncellendi (ortak geliÅŸtirme ÅŸifresiyle).", created);
        }

        var notes = await DemoMeetingNoteSeeder.SeedAsync(db, scope.ServiceProvider.GetRequiredService<IAppClock>());
        if (notes > 0)
        {
            logger.LogInformation("{Count} demo gÃ¶rÃ¼ÅŸme notu eklendi.", notes);
        }

        var appointments = await DemoAppointmentSeeder.SeedAsync(db, scope.ServiceProvider.GetRequiredService<IAppClock>(),
            scope.ServiceProvider.GetRequiredService<IOptions<AppointmentOptions>>().Value.SlotMinutes);
        if (appointments > 0)
        {
            logger.LogInformation("{Count} demo randevu ve danÄ±ÅŸman mÃ¼saitliÄŸi eklendi.", appointments);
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
            logger.LogInformation("Demo mÃ¼fredat yÃ¼klendi: {Count} ders.", curriculumCourses);
        }
    }
}
