using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using OgrenciDanismanlik.Domain.Entities;

namespace OgrenciDanismanlik.Application.Common;

/// <summary>
/// İş kurallarının veritabanına eriştiği arayüz. Infrastructure'daki AppDbContext tarafından uygulanır.
/// OBİS kaynaklı tablolar burada okunur ama değiştirilmez (yalnızca ObisSyncService yazar).
/// </summary>
public interface IApplicationDbContext
{
    DbSet<Department> Departments { get; }
    DbSet<Student> Students { get; }
    DbSet<Advisor> Advisors { get; }
    DbSet<StudentTermResult> StudentTermResults { get; }
    DbSet<Term> Terms { get; }
    DbSet<AdvisorAssignment> AdvisorAssignments { get; }
    DbSet<MeetingNote> MeetingNotes { get; }
    DbSet<Alert> Alerts { get; }
    DbSet<DepartmentSettings> DepartmentSettings { get; }
    DbSet<AdvisorAvailability> AdvisorAvailabilities { get; }
    DbSet<Appointment> Appointments { get; }
    DbSet<Document> Documents { get; }
    DbSet<DocumentCategory> DocumentCategories { get; }
    DbSet<DocumentCategoryStudent> DocumentCategoryStudents { get; }
    DbSet<Notification> Notifications { get; }
    DbSet<SyncRun> SyncRuns { get; }
    DbSet<StudentInfoForm> StudentInfoForms { get; }
    DbSet<StudentScholarship> StudentScholarships { get; }
    DbSet<StudentPhoto> StudentPhotos { get; }
    DbSet<ScholarshipScoringSettings> ScholarshipScoringSettings { get; }
    DbSet<EmailTemplate> EmailTemplates { get; }
    DbSet<EmailBatch> EmailBatches { get; }
    DbSet<EmailMessage> EmailMessages { get; }
    DbSet<ObisConnectionSettings> ObisConnectionSettings { get; }
    DbSet<ConsentRecord> ConsentRecords { get; }

    /// <summary>Birden fazla SaveChanges'ı tek transaction'da toplamak için (ör. eski atamayı kapat + yenisini aç).</summary>
    DatabaseFacade Database { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
