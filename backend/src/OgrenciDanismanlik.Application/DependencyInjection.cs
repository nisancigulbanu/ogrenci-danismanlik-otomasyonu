using Microsoft.Extensions.DependencyInjection;
using OgrenciDanismanlik.Application.AdvisorAssignments;
using OgrenciDanismanlik.Application.Alerts;
using OgrenciDanismanlik.Application.Appointments;
using OgrenciDanismanlik.Application.Archive;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Dashboard;
using OgrenciDanismanlik.Application.Documents;
using OgrenciDanismanlik.Application.Emails;
using OgrenciDanismanlik.Application.InfoForms;
using OgrenciDanismanlik.Application.MeetingNotes;
using OgrenciDanismanlik.Application.Notifications;
using OgrenciDanismanlik.Application.Obis;
using OgrenciDanismanlik.Application.Scholarships;
using OgrenciDanismanlik.Application.Settings;
using OgrenciDanismanlik.Application.Students;
using OgrenciDanismanlik.Application.Terms;

namespace OgrenciDanismanlik.Application;

public static class DependencyInjection
{
    /// <summary>
    /// İş kuralı servislerini kaydeder. Servisler eklendikçe burada tanımlanır.
    /// </summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // Tek saat noktası: "bugün" ve "şimdi" ayardaki saat diliminden (Europe/Istanbul) hesaplanır
        services.AddSingleton<IAppClock, AppClock>();
        services.AddScoped<IStudentAccessPolicy, StudentAccessPolicy>();
        services.AddScoped<IStudentQueryService, StudentQueryService>();
        services.AddScoped<ITermCalendar, TermCalendar>();
        services.AddScoped<IMeetingNoteService, MeetingNoteService>();
        services.AddScoped<IMeetingNoteExportService, MeetingNoteExportService>();
        services.AddScoped<IMeetingMinutesService, MeetingMinutesService>();
        services.AddScoped<IAdvisorAssignmentService, AdvisorAssignmentService>();
        services.AddScoped<IAlertEvaluator, AlertEvaluator>();
        services.AddScoped<IAlertService, AlertService>();
        services.AddScoped<IDepartmentSettingsService, DepartmentSettingsService>();
        services.AddScoped<IObisConnectionService, ObisConnectionService>();
        services.AddScoped<IAdvisorDashboardService, AdvisorDashboardService>();
        services.AddScoped<IStudentDashboardService, StudentDashboardService>();
        services.AddScoped<IAvailabilityService, AvailabilityService>();
        services.AddScoped<IDepartmentAvailabilityService, DepartmentAvailabilityService>();
        services.AddScoped<IAppointmentService, AppointmentService>();
        services.AddScoped<IAppointmentAcknowledgementService, AppointmentAcknowledgementService>();
        services.AddScoped<IDocumentService, DocumentService>();
        services.AddScoped<IDocumentCategoryService, DocumentCategoryService>();
        services.AddScoped<INotifier, Notifier>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<ISyncAdminService, SyncAdminService>();
        services.AddScoped<IInfoFormService, InfoFormService>();
        services.AddScoped<IPhotoService, PhotoService>();
        services.AddScoped<IScholarshipScoreService, ScholarshipScoreService>();
        services.AddScoped<IScholarshipScoreCalculator, ScholarshipScoreCalculator>();
        services.AddScoped<IEmailTemplateService, EmailTemplateService>();
        services.AddScoped<IEmailService, EmailService>();
        services.AddScoped<IStudentEmailService, StudentEmailService>();
        services.AddScoped<IEmailDispatcher, EmailDispatcher>();
        services.AddScoped<IArchiveService, ArchiveService>();
        services.AddScoped<IStudentArchiveService, StudentArchiveService>();
        return services;
    }
}
