using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.DependencyInjection;
using OgrenciDanismanlik.Application.Appointments;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.Auth;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Documents;
using OgrenciDanismanlik.Application.Emails;
using OgrenciDanismanlik.Application.MeetingNotes;
using OgrenciDanismanlik.Application.Obis;
using OgrenciDanismanlik.Application.Students;
using OgrenciDanismanlik.Infrastructure.Auditing;
using OgrenciDanismanlik.Infrastructure.Email;
using OgrenciDanismanlik.Infrastructure.Export;
using OgrenciDanismanlik.Infrastructure.Identity;
using OgrenciDanismanlik.Infrastructure.Obis.Fake;
using OgrenciDanismanlik.Infrastructure.Obis.Http;
using OgrenciDanismanlik.Infrastructure.Obis;
using OgrenciDanismanlik.Infrastructure.Persistence;
using OgrenciDanismanlik.Infrastructure.Storage;
using OgrenciDanismanlik.Application.InfoForms;

namespace OgrenciDanismanlik.Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// Veritabanı, kimlik doğrulama, OBİS veri kaynağı ve dosya depolama gibi dış bağımlılıkları kaydeder.
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException(
                "ConnectionStrings:Default tanımlı değil. Geliştirmede user-secrets ile ayarlayın (bkz. README).");

        services.AddScoped<AuditSaveChangesInterceptor>();
        // Geliştirmede OBİS kaynağı seçilebilir (Obis:SourceSwitch); her kaynağın kendi veritabanı vardır.
        // Seçim kapalıysa bağlantı dizesi olduğu gibi kullanılır.
        services.AddDbContext<AppDbContext>((serviceProvider, options) => options
            .UseSqlServer(serviceProvider.GetRequiredService<IObisSourceSelector>().ResolveConnectionString(connectionString))
            .AddInterceptors(serviceProvider.GetRequiredService<AuditSaveChangesInterceptor>()));
        services.AddScoped<IApplicationDbContext>(serviceProvider => serviceProvider.GetRequiredService<AppDbContext>());
        services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database");

        services.TryAddSingleton(TimeProvider.System);
        services.AddHttpContextAccessor();
        services.AddScoped<IAuditLogger, AuditLogger>();

        // Yüklenen belgeler sunucu diskinde (CLAUDE.md ilke 8)
        services.Configure<DocumentOptions>(configuration.GetSection(DocumentOptions.SectionName));
        services.AddSingleton<IDocumentStorage, LocalDocumentStorage>();
        services.AddSingleton<IStudentListExcelWriter, StudentListExcelWriter>();
        services.AddSingleton<IMeetingNoteExcelWriter, MeetingNoteExcelWriter>();
        services.AddSingleton<IInfoFormPdfWriter, InfoFormPdfWriter>();
        services.AddSingleton<IDepartmentAvailabilityExcelWriter, DepartmentAvailabilityExcelWriter>();
        services.AddSingleton<IDepartmentAvailabilityPdfWriter, DepartmentAvailabilityPdfWriter>();

        // Mail (8.7): SMTP gönderici ve kuyruk/hatırlatma görevi; Email:Enabled false iken görev başlamaz
        services.Configure<EmailOptions>(configuration.GetSection(EmailOptions.SectionName));
        services.TryAddSingleton<IEmailSender, SmtpEmailSender>();
        services.AddHostedService<EmailBackgroundService>();

        AddIdentity(services, configuration);
        AddObis(services, configuration);

        return services;
    }

    private static void AddIdentity(IServiceCollection services, IConfiguration configuration)
    {
        // Identity yalnızca hesap, rol ve kilitlenme sayacı için kullanılır; şifre tutulmaz (doğrulama OBİS'te)
        services.AddIdentityCore<AppUser>(options =>
            {
                options.Lockout.MaxFailedAccessAttempts = AuthService.MaxFailedAttempts;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(AuthService.LockoutMinutes);
                options.Lockout.AllowedForNewUsers = true;
            })
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddErrorDescriber<TurkishIdentityErrorDescriber>();

        services.Configure<AuthOptions>(configuration.GetSection(AuthOptions.SectionName));
        services.Configure<LoginOptions>(configuration.GetSection(LoginOptions.SectionName));
        services.Configure<KvkkOptions>(configuration.GetSection(KvkkOptions.SectionName));
        services.AddSingleton<IKvkkNoticeProvider, KvkkNoticeProvider>();
        services.AddScoped<IAuthService, AuthService>();
    }

    private static void AddObis(IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(ObisOptions.SectionName);
        services.Configure<ObisOptions>(section);

        // Geliştirmede kaynak seçimi (sahte OBİS / okul test servisi); kapalıyken hiçbir şeyi değiştirmez
        services.AddSingleton<IObisSourceSelector, ObisSourceSelector>();
        services.AddSingleton<ObisSourceSwitcher>();

        var source = section.GetValue<string>(nameof(ObisOptions.Source)) ?? "Fake";
        switch (source)
        {
            case "Fake":
                services.AddSingleton<IObisDataSource, FakeObisDataSource>();
                services.AddSingleton<IObisAuthenticator, FakeObisAuthenticator>();
                break;
            case "Http":
                var http = section.GetSection(nameof(ObisOptions.Http)).Get<HttpSourceOptions>() ?? new HttpSourceOptions();
                if (!Uri.TryCreate(http.BaseUrl, UriKind.Absolute, out var baseUrl))
                {
                    throw new InvalidOperationException("Obis:Http:BaseUrl ayarı eksik veya geçersiz (ör. http://localhost:5250/testapi).");
                }
                void Configure(HttpClient client)
                {
                    // Göreli yollar ("api/...") kök adrese eklensin diye sonda "/" olmalı
                    client.BaseAddress = new Uri(baseUrl.ToString().TrimEnd('/') + "/");
                    client.Timeout = TimeSpan.FromSeconds(Math.Max(1, http.TimeoutSeconds));
                    if (!string.IsNullOrEmpty(http.ApiKey))
                    {
                        client.DefaultRequestHeaders.Add("X-Api-Key", http.ApiKey);
                    }
                }
                services.AddHttpClient<IObisDataSource, HttpObisDataSource>(Configure);
                services.AddHttpClient<IObisAuthenticator, HttpObisAuthenticator>(Configure);
                break;
            default:
                throw new InvalidOperationException($"Bilinmeyen OBİS veri kaynağı: '{source}'.");
        }

        services.AddScoped<IObisSyncService, ObisSyncService>();
        services.AddSingleton<ObisSyncRunner>();
        services.AddSingleton<ISyncRunner>(sp => sp.GetRequiredService<ObisSyncRunner>());
        services.Configure<NotificationOptions>(configuration.GetSection(NotificationOptions.SectionName));
        services.AddHostedService<ObisNightlySyncService>();
    }
}
