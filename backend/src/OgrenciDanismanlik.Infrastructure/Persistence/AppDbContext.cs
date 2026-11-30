using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;
using OgrenciDanismanlik.Infrastructure.Identity;

namespace OgrenciDanismanlik.Infrastructure.Persistence;

public class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityDbContext<AppUser>(options), IApplicationDbContext
{
    /// <summary>Açıkken kayıt değişiklikleri audit log'a yazılmaz (senkronizasyon gibi toplu sistem işlemleri için).</summary>
    public bool SuppressEntityAudit { get; set; }

    // OBİS kaynaklı tablolar (uygulama düzenlemez, yalnızca senkronizasyon günceller)
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<Student> Students => Set<Student>();
    public DbSet<Advisor> Advisors => Set<Advisor>();
    public DbSet<Course> Courses => Set<Course>();
    public DbSet<StudentTermResult> StudentTermResults => Set<StudentTermResult>();
    public DbSet<StudentCourseEnrollment> StudentCourseEnrollments => Set<StudentCourseEnrollment>();

    // Yönetici tarafından girilen / projenin kendi tabloları
    public DbSet<Term> Terms => Set<Term>();
    public DbSet<Curriculum> Curricula => Set<Curriculum>();
    public DbSet<CurriculumCourse> CurriculumCourses => Set<CurriculumCourse>();
    public DbSet<AdvisorAssignment> AdvisorAssignments => Set<AdvisorAssignment>();
    public DbSet<MeetingNote> MeetingNotes => Set<MeetingNote>();
    public DbSet<Alert> Alerts => Set<Alert>();
    public DbSet<DepartmentAlertSettings> DepartmentAlertSettings => Set<DepartmentAlertSettings>();
    public DbSet<AdvisorAvailability> AdvisorAvailabilities => Set<AdvisorAvailability>();
    public DbSet<Appointment> Appointments => Set<Appointment>();
    public DbSet<Document> Documents => Set<Document>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<SyncRun> SyncRuns => Set<SyncRun>();
    public DbSet<StudentInfoForm> StudentInfoForms => Set<StudentInfoForm>();
    public DbSet<StudentScholarship> StudentScholarships => Set<StudentScholarship>();
    public DbSet<StudentPhoto> StudentPhotos => Set<StudentPhoto>();
    public DbSet<ScholarshipScoringSettings> ScholarshipScoringSettings => Set<ScholarshipScoringSettings>();

    // Kimlik doğrulama (Identity tabloları base sınıftan gelir)
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Identity tablolarının (AspNetUsers, AspNetRoles ...) tanımı
        base.OnModelCreating(modelBuilder);

        // Configurations klasöründeki tüm IEntityTypeConfiguration sınıflarını uygular
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Enum'lar veritabanında okunabilir olsun diye metin olarak saklanır ("Active", "Fall" ...)
        configurationBuilder.Properties<StudentStatus>().HaveConversion<string>().HaveMaxLength(30);
        configurationBuilder.Properties<EducationType>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<TermSeason>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<EnrollmentStatus>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<AssignmentSource>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<MeetingType>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<MeetingTopic>().HaveConversion<string>().HaveMaxLength(30);
        configurationBuilder.Properties<AlertType>().HaveConversion<string>().HaveMaxLength(30);
        configurationBuilder.Properties<AppointmentStatus>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<DocumentType>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<DocumentStatus>().HaveConversion<string>().HaveMaxLength(20);
        // Bilgi formu (5.4) seçenekleri
        configurationBuilder.Properties<Gender>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<MaritalStatus>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<BloodType>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<StudentHousing>().HaveConversion<string>().HaveMaxLength(30);
        configurationBuilder.Properties<ParentsRelationship>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<FamilyHome>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<EducationLevel>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<EmploymentStatus>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<StudentEmployment>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<ScholarshipType>().HaveConversion<string>().HaveMaxLength(20);

        // Not ortalamaları 0.00–4.00 aralığında
        configurationBuilder.Properties<decimal>().HavePrecision(3, 2);

        // Tüm zamanlar UTC saklanır; okurken de UTC olarak işaretlenir ki JSON'da "Z" ile dönsün
        // (aksi halde istemci saati yerel saat sanıp Türkiye'de 3 saat kaydırır)
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        configurationBuilder.Properties<DateTime?>().HaveConversion<UtcDateTimeConverter>();
    }

    private sealed class UtcDateTimeConverter() : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTime, DateTime>(
        value => value.Kind == DateTimeKind.Utc ? value : value.ToUniversalTime(),
        value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
