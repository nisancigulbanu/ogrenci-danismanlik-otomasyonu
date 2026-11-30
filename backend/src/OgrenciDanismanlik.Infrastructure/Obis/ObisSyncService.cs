using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OgrenciDanismanlik.Application.AdvisorAssignments;
using OgrenciDanismanlik.Application.Alerts;
using OgrenciDanismanlik.Application.Appointments;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Notifications;
using OgrenciDanismanlik.Application.Obis;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;
using OgrenciDanismanlik.Infrastructure.Persistence;

namespace OgrenciDanismanlik.Infrastructure.Obis;

/// <summary>
/// OBİS verisini yerel veritabanına aktarır (rapor 8.6):
/// yeni kayıtları ekler, değişenleri günceller, OBİS'ten artık gelmeyen öğrenci/danışmanları pasife alır.
/// Tüm işlem tek transaction'dır; hata olursa hiçbir değişiklik kalmaz ve mevcut veri korunur.
/// </summary>
public class ObisSyncService(
    AppDbContext db,
    IObisDataSource source,
    IAlertEvaluator alertEvaluator,
    IAppClock clock,
    IOptions<ObisOptions> options,
    INotifier notifier,
    ILogger<ObisSyncService> logger) : IObisSyncService
{
    public async Task<ObisSyncResult> RunAsync(
        SyncTrigger trigger = SyncTrigger.Scheduled, string? triggeredByUserId = null, bool notify = true,
        CancellationToken cancellationToken = default)
    {
        var startedAt = clock.UtcNow;
        var counter = new SyncCounter();

        // Toplu sistem işlemi: binlerce kaydı tek tek audit log'a yazmak yerine SyncRuns'a özet yazılır
        db.SuppressEntityAudit = true;
        try
        {
            var snapshot = await source.GetSnapshotAsync(cancellationToken);

            // Rapor 8.6 adım 4: yazmadan önce doğrula; geçersiz veri hiçbir tabloya dokunmaz
            var validationErrors = ObisSnapshotValidator.Validate(snapshot, options.Value.GetEmailDomains());
            if (validationErrors.Count > 0)
            {
                throw new ObisValidationException(ObisSnapshotValidator.Summarize(validationErrors));
            }

            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

            var departments = await SyncDepartmentsAsync(snapshot, counter, cancellationToken);
            var advisors = await SyncAdvisorsAsync(snapshot, departments, startedAt, counter, cancellationToken);
            await SyncDepartmentHeadsAsync(snapshot, departments, advisors, counter, cancellationToken);
            var students = await SyncStudentsAsync(snapshot, departments, advisors, startedAt, counter, cancellationToken);
            var terms = await SyncTermsAsync(snapshot, counter, cancellationToken);
            var courses = await SyncCoursesAsync(snapshot, counter, cancellationToken);
            await SyncTermResultsAsync(snapshot, students, terms, counter, cancellationToken);
            await SyncEnrollmentsAsync(snapshot, students, courses, terms, counter, cancellationToken);
            await SyncAssignmentsAsync(snapshot, students, advisors, clock.Today, counter, notify, cancellationToken);

            db.SyncRuns.Add(NewRun(startedAt, counter, trigger, triggeredByUserId, succeeded: true, error: null));
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            await EvaluateAlertsAsync(notify, cancellationToken);

            logger.LogInformation(
                "OBİS senkronizasyonu tamamlandı: {Inserted} eklendi, {Updated} güncellendi, {Deactivated} pasife alındı, {ManualConflicts} elle atama korundu.",
                counter.Inserted, counter.Updated, counter.Deactivated, counter.ManualConflicts);
            return new ObisSyncResult(true, counter.Inserted, counter.Updated, counter.Deactivated, null);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Transaction commit edilmediği için geri alındı; izlenen (yarım kalmış) değişiklikleri de bırak
            db.ChangeTracker.Clear();
            logger.LogError(ex, "OBİS senkronizasyonu başarısız oldu; mevcut veri korundu.");

            db.SyncRuns.Add(NewRun(startedAt, new SyncCounter(), trigger, triggeredByUserId, succeeded: false, error: Truncate(ex.Message, 2000)));
            // Rapor 8.6 adım 8: sistem yöneticisine bildirim (çalışma kaydıyla aynı kayıtta)
            await notifier.SyncFailedAsync(startedAt, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            return new ObisSyncResult(false, 0, 0, 0, ex.Message);
        }
        finally
        {
            db.SuppressEntityAudit = false;
        }
    }

    /// <summary>
    /// Güncel veriyle uyarı kurallarını yeniden değerlendirir (rapor 8.6, adım 6). OBİS verisi zaten kaydedildiği için
    /// buradaki bir hata senkronizasyonu başarısız saymaz; loglanır, bir sonraki çalışmada tekrar denenir.
    /// </summary>
    private async Task EvaluateAlertsAsync(bool notify, CancellationToken cancellationToken)
    {
        db.ChangeTracker.Clear();
        try
        {
            var result = await alertEvaluator.EvaluateAsync(notify: notify, cancellationToken: cancellationToken);
            logger.LogInformation("Uyarılar değerlendirildi: {Created} yeni, {Reopened} yeniden açıldı, {Resolved} kapandı.",
                result.Created, result.Reopened, result.Resolved);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            db.ChangeTracker.Clear();
            logger.LogError(ex, "Uyarı değerlendirmesi başarısız oldu; OBİS verisi güncellendi, uyarılar bir sonraki çalışmada yenilenecek.");
        }
    }

    private async Task<Dictionary<string, Department>> SyncDepartmentsAsync(
        ObisSnapshot snapshot, SyncCounter counter, CancellationToken ct)
    {
        var existing = await db.Departments.ToDictionaryAsync(d => d.Code, ct);
        foreach (var item in snapshot.Departments)
        {
            if (!existing.TryGetValue(item.Code, out var department))
            {
                department = new Department { Code = item.Code, Name = item.Name, FacultyName = item.FacultyName };
                db.Departments.Add(department);
                existing[item.Code] = department;
            }
            department.Name = item.Name;
            department.FacultyName = item.FacultyName;
        }
        await SaveAsync(counter, ct);
        return existing;
    }

    /// <summary>
    /// Bölüm başkanını yazar. Danışmanlar bölümlerden sonra kaydedildiği için ayrı adımdır.
    /// OBİS'te başkan boş gelirse yereldeki de boşaltılır (OBİS veri sahibidir).
    /// </summary>
    private async Task SyncDepartmentHeadsAsync(
        ObisSnapshot snapshot, Dictionary<string, Department> departments, Dictionary<string, Advisor> advisors,
        SyncCounter counter, CancellationToken ct)
    {
        foreach (var item in snapshot.Departments)
        {
            departments[item.Code].HeadAdvisorId = string.IsNullOrWhiteSpace(item.HeadStaffCode)
                ? null
                : Lookup(advisors, item.HeadStaffCode, "danışman").Id;
        }
        await SaveAsync(counter, ct);
    }

    private async Task<Dictionary<string, Advisor>> SyncAdvisorsAsync(
        ObisSnapshot snapshot, Dictionary<string, Department> departments, DateTime now, SyncCounter counter, CancellationToken ct)
    {
        var existing = await db.Advisors.ToDictionaryAsync(a => a.StaffCode, ct);
        foreach (var item in snapshot.Advisors)
        {
            var departmentId = Lookup(departments, item.DepartmentCode, "bölüm").Id;
            if (!existing.TryGetValue(item.StaffCode, out var advisor))
            {
                advisor = new Advisor
                {
                    StaffCode = item.StaffCode, Title = item.Title, FirstName = item.FirstName,
                    LastName = item.LastName, Email = item.Email
                };
                db.Advisors.Add(advisor);
                existing[item.StaffCode] = advisor;
            }
            advisor.Title = item.Title;
            advisor.FirstName = item.FirstName;
            advisor.LastName = item.LastName;
            advisor.Email = item.Email;
            advisor.DepartmentId = departmentId;
            advisor.IsActive = true;
            advisor.LastSyncedAt = now;
        }

        var incoming = snapshot.Advisors.Select(a => a.StaffCode).ToHashSet();
        foreach (var advisor in existing.Values.Where(a => a.IsActive && !incoming.Contains(a.StaffCode)))
        {
            advisor.IsActive = false;
            counter.Deactivated++;
        }

        await SaveAsync(counter, ct);
        return existing;
    }

    private async Task<Dictionary<string, Student>> SyncStudentsAsync(
        ObisSnapshot snapshot, Dictionary<string, Department> departments, Dictionary<string, Advisor> advisors,
        DateTime now, SyncCounter counter, CancellationToken ct)
    {
        // OBİS'teki danışman öğrenci kaydına yazılır (OBİS'te danışmanı yoksa boş). Danışmanlar bu adımdan önce
        // kaydedildiği için Id'leri hazırdır. Elle atama OBİS'ten farklıysa "uyuşmayan atamalar" bu alandan hesaplanır.
        var obisAdvisorIds = snapshot.AdvisorAssignments.ToDictionary(
            a => a.StudentNumber, a => Lookup(advisors, a.StaffCode, "danışman").Id);

        var existing = await db.Students.ToDictionaryAsync(s => s.StudentNumber, ct);
        foreach (var item in snapshot.Students)
        {
            var departmentId = Lookup(departments, item.DepartmentCode, "bölüm").Id;
            if (!existing.TryGetValue(item.StudentNumber, out var student))
            {
                student = new Student
                {
                    StudentNumber = item.StudentNumber, FirstName = item.FirstName, LastName = item.LastName, Email = item.Email
                };
                db.Students.Add(student);
                existing[item.StudentNumber] = student;
            }
            student.FirstName = item.FirstName;
            student.LastName = item.LastName;
            student.DepartmentId = departmentId;
            student.ClassYear = item.ClassYear;
            student.Status = item.Status;
            student.Email = item.Email;
            student.EnrolledOn = item.EnrolledOn;
            student.Gpa = item.Gpa;
            student.TotalEcts = item.TotalEcts;
            student.EducationType = item.EducationType;
            student.CanGraduate = item.CanGraduate;
            student.HasDisciplinaryPenalty = item.HasDisciplinaryPenalty;
            student.ExceedsNormalDuration = item.ExceedsNormalDuration;
            student.ObisAdvisorId = obisAdvisorIds.TryGetValue(item.StudentNumber, out var obisAdvisorId) ? obisAdvisorId : null;
            student.IsActive = true;
            student.LastSyncedAt = now;
        }

        var incoming = snapshot.Students.Select(s => s.StudentNumber).ToHashSet();
        foreach (var student in existing.Values.Where(s => s.IsActive && !incoming.Contains(s.StudentNumber)))
        {
            student.IsActive = false;
            counter.Deactivated++;
        }

        await SaveAsync(counter, ct);
        return existing;
    }

    /// <summary>Eksik dönemleri ekler; mevcut dönemlerin tarihleri yönetici tarafından düzenlenebildiği için değiştirilmez.</summary>
    private async Task<Dictionary<(string, TermSeason), Term>> SyncTermsAsync(
        ObisSnapshot snapshot, SyncCounter counter, CancellationToken ct)
    {
        var existing = await db.Terms.ToDictionaryAsync(t => (t.AcademicYear, t.Season), ct);
        foreach (var item in snapshot.Terms)
        {
            if (existing.ContainsKey((item.AcademicYear, item.Season)))
            {
                continue;
            }
            var term = new Term
            {
                AcademicYear = item.AcademicYear, Season = item.Season, StartDate = item.StartDate, EndDate = item.EndDate
            };
            db.Terms.Add(term);
            existing[(item.AcademicYear, item.Season)] = term;
        }
        await SaveAsync(counter, ct);
        return existing;
    }

    private async Task<Dictionary<string, Course>> SyncCoursesAsync(
        ObisSnapshot snapshot, SyncCounter counter, CancellationToken ct)
    {
        var existing = await db.Courses.ToDictionaryAsync(c => c.Code, ct);
        foreach (var item in snapshot.Courses)
        {
            if (!existing.TryGetValue(item.Code, out var course))
            {
                course = new Course { Code = item.Code, Name = item.Name };
                db.Courses.Add(course);
                existing[item.Code] = course;
            }
            course.Name = item.Name;
            course.Credit = item.Credit;
            course.Ects = item.Ects;
        }
        await SaveAsync(counter, ct);
        return existing;
    }

    private async Task SyncTermResultsAsync(
        ObisSnapshot snapshot, Dictionary<string, Student> students, Dictionary<(string, TermSeason), Term> terms,
        SyncCounter counter, CancellationToken ct)
    {
        var existing = await db.StudentTermResults.ToDictionaryAsync(r => (r.StudentId, r.TermId), ct);
        var incomingKeys = new HashSet<(int, int)>();

        foreach (var item in snapshot.TermResults)
        {
            var studentId = Lookup(students, item.StudentNumber, "öğrenci").Id;
            var termId = Lookup(terms, (item.AcademicYear, item.Season), "dönem").Id;
            incomingKeys.Add((studentId, termId));

            if (!existing.TryGetValue((studentId, termId), out var result))
            {
                result = new StudentTermResult { StudentId = studentId, TermId = termId };
                db.StudentTermResults.Add(result);
            }
            result.TermGpa = item.TermGpa;
            result.EctsEarned = item.EctsEarned;
        }

        RemoveMissingForSyncedStudents(existing, incomingKeys, snapshot, students);
        await SaveAsync(counter, ct);
    }

    private async Task SyncEnrollmentsAsync(
        ObisSnapshot snapshot, Dictionary<string, Student> students, Dictionary<string, Course> courses,
        Dictionary<(string, TermSeason), Term> terms, SyncCounter counter, CancellationToken ct)
    {
        var existing = await db.StudentCourseEnrollments.ToDictionaryAsync(e => (e.StudentId, e.CourseId, e.TermId), ct);
        var incomingKeys = new HashSet<(int, int, int)>();

        foreach (var item in snapshot.Enrollments)
        {
            var studentId = Lookup(students, item.StudentNumber, "öğrenci").Id;
            var courseId = Lookup(courses, item.CourseCode, "ders").Id;
            var termId = Lookup(terms, (item.AcademicYear, item.Season), "dönem").Id;
            incomingKeys.Add((studentId, courseId, termId));

            if (!existing.TryGetValue((studentId, courseId, termId), out var enrollment))
            {
                enrollment = new StudentCourseEnrollment { StudentId = studentId, CourseId = courseId, TermId = termId };
                db.StudentCourseEnrollments.Add(enrollment);
            }
            enrollment.LetterGrade = item.LetterGrade;
            enrollment.Status = item.Status;
            enrollment.AttemptNumber = item.AttemptNumber;
            enrollment.AbsenceCount = item.AbsenceCount;
            enrollment.AbsenceLimit = item.AbsenceLimit;
        }

        // Ders bırakma vb. nedenle OBİS'ten kalkan ders kayıtları silinir (OBİS'e ait veri, projeye ait bağlı kayıt yok)
        RemoveMissingForSyncedStudents(existing, incomingKeys, snapshot, students);
        await SaveAsync(counter, ct);
    }

    /// <summary>
    /// OBİS'teki güncel danışman yereldeki aktif atamadan farklıysa eski atama kapatılır, yenisi açılır (geçmiş korunur).
    /// İstisna: aktif atama bölüm yetkilisince elle (Manual) yapılmışsa ona dokunulmaz; elle atama kazanır.
    /// Atlanan kayıt loglanır ve öğrencinin ObisAdvisorId alanı sayesinde "OBİS ile uyuşmayan atamalar" listesinde görünür.
    /// OBİS'ten kalkan öğrencinin aktif ataması kapatılır.
    /// </summary>
    private async Task SyncAssignmentsAsync(
        ObisSnapshot snapshot, Dictionary<string, Student> students, Dictionary<string, Advisor> advisors,
        DateOnly today, SyncCounter counter, bool notify, CancellationToken ct)
    {
        var active = await db.AdvisorAssignments.Where(a => a.EndDate == null).ToDictionaryAsync(a => a.StudentId, ct);
        var toCreate = new List<AdvisorAssignment>();
        var changes = new List<AdvisorChange>();

        foreach (var item in snapshot.AdvisorAssignments)
        {
            var student = Lookup(students, item.StudentNumber, "öğrenci");
            var advisor = Lookup(advisors, item.StaffCode, "danışman");

            if (active.TryGetValue(student.Id, out var current))
            {
                if (current.AdvisorId == advisor.Id)
                {
                    continue;
                }
                if (current.Source == AssignmentSource.Manual)
                {
                    counter.ManualConflicts++;
                    logger.LogWarning(
                        "Elle yapılan atama korundu, OBİS ile uyuşmuyor: öğrenci {StudentId}, sistemdeki danışman {LocalAdvisorId}, OBİS'teki danışman {ObisAdvisorId}.",
                        student.Id, current.AdvisorId, advisor.Id);
                    continue;
                }
                current.EndDate = Max(current.StartDate, item.StartDate);
            }
            changes.Add(new AdvisorChange(student.Id, current?.AdvisorId, advisor.Id));
            toCreate.Add(new AdvisorAssignment
            {
                StudentId = student.Id, AdvisorId = advisor.Id, StartDate = item.StartDate, Source = AssignmentSource.Obis
            });
        }

        // OBİS'ten kalkan öğrencinin ve bölümle kaydı biten öğrencinin (mezun, kaydı silinmiş, yatay geçiş) ataması kapatılır.
        // Elle yapılmış atama da kapanır: öğrenci artık bölümde değildir.
        foreach (var student in students.Values.Where(s => !s.IsActive || !AdvisorAssignmentRules.IsEnrolledStatus(s.Status)))
        {
            if (active.TryGetValue(student.Id, out var current) && current.EndDate is null)
            {
                current.EndDate = Max(current.StartDate, today);
            }
        }

        // Önce eski atamalar kapatılır, sonra yenileri eklenir; aksi halde "tek aktif atama" index'i ihlal edilir
        await SaveAsync(counter, ct);
        db.AdvisorAssignments.AddRange(toCreate);
        await SaveAsync(counter, ct);

        // Danışmanı değişen veya ataması kapanan öğrencilerin eski danışmanla olan açık randevuları iptal edilir (3.1)
        // (projenin kendi verisidir; OBİS sayaçlarına katılmaz)
        var cancelled = await AppointmentQueries.CancelForEndedAssignmentsAsync(db, studentIds: null, clock.LocalNow, clock.UtcNow, ct);
        if (notify)
        {
            await notifier.AdvisorsChangedAsync(changes, cancelled, ct);
        }
        await db.SaveChangesAsync(ct);
    }

    private void RemoveMissingForSyncedStudents<TKey, TEntity>(
        Dictionary<TKey, TEntity> existing, HashSet<TKey> incomingKeys, ObisSnapshot snapshot, Dictionary<string, Student> students)
        where TKey : notnull
        where TEntity : class
    {
        var syncedStudentIds = snapshot.Students.Select(s => students[s.StudentNumber].Id).ToHashSet();
        foreach (var (key, entity) in existing)
        {
            var studentId = (int)db.Entry(entity).Property("StudentId").CurrentValue!;
            if (syncedStudentIds.Contains(studentId) && !incomingKeys.Contains(key))
            {
                db.Remove(entity);
            }
        }
    }

    /// <summary>Değişiklikleri kaydeder ve sayar. Yalnızca LastSyncedAt'i değişen kayıtlar "güncellendi" sayılmaz.</summary>
    private async Task SaveAsync(SyncCounter counter, CancellationToken ct)
    {
        db.ChangeTracker.DetectChanges();
        foreach (var entry in db.ChangeTracker.Entries())
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    counter.Inserted++;
                    break;
                case EntityState.Deleted:
                    counter.Updated++;
                    break;
                case EntityState.Modified when entry.Properties.Any(p => p.IsModified && p.Metadata.Name != "LastSyncedAt"):
                    counter.Updated++;
                    break;
            }
        }
        await db.SaveChangesAsync(ct);
    }

    private static TValue Lookup<TKey, TValue>(Dictionary<TKey, TValue> map, TKey key, string kind) where TKey : notnull =>
        map.TryGetValue(key, out var value)
            ? value
            // Anahtar mesaja yazılmaz: öğrenci numarası olabilir ve mesaj sistem yöneticisinin ekranında görünür.
            // Doğrulayıcı bu durumu önceden yakalar; bu yalnızca güvenlik ağıdır.
            : throw new InvalidOperationException($"OBİS verisi tutarsız: bilinmeyen {kind} kaydı.");

    private static DateOnly Max(DateOnly a, DateOnly b) => a > b ? a : b;

    private static string Truncate(string value, int length) => value.Length <= length ? value : value[..length];

    private SyncRun NewRun(
        DateTime startedAt, SyncCounter counter, SyncTrigger trigger, string? triggeredByUserId, bool succeeded, string? error) => new()
    {
        Source = options.Value.Source,
        Trigger = trigger,
        TriggeredByUserId = triggeredByUserId,
        StartedAt = startedAt,
        FinishedAt = clock.UtcNow,
        Succeeded = succeeded,
        Inserted = counter.Inserted,
        Updated = counter.Updated,
        Deactivated = counter.Deactivated,
        ErrorMessage = error
    };

    private sealed class SyncCounter
    {
        public int Inserted { get; set; }
        public int Updated { get; set; }
        public int Deactivated { get; set; }

        /// <summary>OBİS'ten farklı olduğu hâlde korunan elle atamalar (yalnızca loglanır).</summary>
        public int ManualConflicts { get; set; }
    }
}

/// <summary>OBİS verisi doğrulamadan geçemedi; mesaj kişi bilgisi içermez (bkz. ObisSnapshotValidator).</summary>
public sealed class ObisValidationException(string message) : Exception(message);
