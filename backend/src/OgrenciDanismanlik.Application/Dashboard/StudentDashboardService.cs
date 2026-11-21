using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Alerts;
using OgrenciDanismanlik.Application.Appointments;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Curricula;
using OgrenciDanismanlik.Application.MeetingNotes;
using OgrenciDanismanlik.Application.Students;
using OgrenciDanismanlik.Application.Terms;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Dashboard;

public interface IStudentDashboardService
{
    Task<ServiceResult<StudentDashboard>> GetAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Öğrenci ana sayfası. Yalnızca giriş yapmış öğrencinin kendi verisi (IStudentAccessPolicy) okunur. Tek istekte
/// döndüğü için öğrenci kaydı görüntüleme audit'e bir kez yazılır.
/// </summary>
public class StudentDashboardService(
    IApplicationDbContext db,
    IStudentAccessPolicy accessPolicy,
    ICurrentUser currentUser,
    IAuditLogger audit,
    ICurriculumProgressCalculator curriculumProgress,
    ITermCalendar termCalendar,
    IAppClock clock) : IStudentDashboardService
{
    /// <summary>Ana sayfada gösterilen en fazla öneri ve not sayısı (toplamlar ayrıca döner).</summary>
    internal const int ListLimit = 3;

    public async Task<ServiceResult<StudentDashboard>> GetAsync(CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsInRole(Roles.Student) || currentUser.StudentId is not { } studentId)
        {
            return ServiceResult<StudentDashboard>.Fail(ServiceError.Forbidden, "Öğrenci ana sayfasını yalnızca öğrenciler görebilir.");
        }
        switch (await accessPolicy.CheckDetailAccessAsync(studentId, cancellationToken))
        {
            case StudentAccessResult.NotFound:
                return ServiceResult<StudentDashboard>.Fail(ServiceError.NotFound, "Öğrenci bulunamadı.");
            case StudentAccessResult.Forbidden:
                return ServiceResult<StudentDashboard>.Fail(ServiceError.Forbidden, "Bu bilgileri görme yetkiniz yok.");
        }

        var now = clock.LocalNow;
        var student = await db.Students.AsNoTracking().SingleAsync(s => s.Id == studentId, cancellationToken);

        var advisor = await db.AdvisorAssignments.AsNoTracking()
            .Where(a => a.StudentId == studentId && a.EndDate == null)
            .Select(a => new AppointmentAdvisorInfo(a.Advisor.Title, a.Advisor.FirstName, a.Advisor.LastName, a.Advisor.Email,
                a.Advisor.Department.Name, a.Advisor.Department.FacultyName))
            .SingleOrDefaultAsync(cancellationToken);

        var academic = await AcademicSummaryAsync(student, cancellationToken);

        // Randevular: öğrencinin tüm randevuları (eski danışmanla olanlar danışman değişiminde iptal edilir, K-55)
        var appointments = db.Appointments.AsNoTracking()
            .Where(a => a.StudentId == studentId)
            .Where(AppointmentQueries.NotStarted(now));
        var upcoming = appointments.Where(a => a.Status == AppointmentStatus.Approved);
        var proposed = appointments.Where(a => a.Status == AppointmentStatus.Proposed);
        var nextAppointment = await upcoming
            .OrderBy(a => a.Date).ThenBy(a => a.StartTime)
            .Select(a => new StudentDashboardAppointment(a.Id, a.Date, a.StartTime, a.MeetingType, a.Topic))
            .FirstOrDefaultAsync(cancellationToken);
        var proposals = await proposed
            .OrderBy(a => a.Date).ThenBy(a => a.StartTime)
            .Take(ListLimit)
            .Select(a => new StudentDashboardAppointment(a.Id, a.Date, a.StartTime, a.MeetingType, a.Topic))
            .ToListAsync(cancellationToken);
        var upcomingCount = await upcoming.CountAsync(cancellationToken);
        var proposedCount = await proposed.CountAsync(cancellationToken);
        var pendingCount = await appointments.CountAsync(a => a.Status == AppointmentStatus.Pending, cancellationToken);

        // Belgeler: düzeltme istenip henüz düzeltilmiş sürümü gönderilmemiş olanlar ve incelemeyi bekleyenler
        var documents = db.Documents.AsNoTracking().Where(d => d.StudentId == studentId);
        var correctionCount = await documents.CountAsync(d =>
            d.Status == DocumentStatus.CorrectionRequested && !db.Documents.Any(r => r.ReplacesDocumentId == d.Id), cancellationToken);
        var documentPendingCount = await documents.CountAsync(d => d.Status == DocumentStatus.Pending, cancellationToken);

        // Notlar: yalnızca paylaşılanlar, takip bilgisi olmadan (K-20)
        var notes = SharedNoteQueries.ForStudent(db, studentId);
        var sharedNotes = await notes.Take(ListLimit).ToListAsync(cancellationToken);
        var sharedNoteCount = await notes.CountAsync(cancellationToken);

        await audit.LogAsync(AuditActions.StudentViewed, currentUser.UserId, nameof(Student), studentId.ToString(),
            details: "Ana sayfa", cancellationToken: cancellationToken);

        return ServiceResult<StudentDashboard>.Ok(new StudentDashboard(
            clock.Today,
            student.FirstName,
            advisor,
            academic,
            nextAppointment,
            upcomingCount,
            proposals,
            proposedCount,
            pendingCount,
            correctionCount,
            documentPendingCount,
            sharedNotes,
            sharedNoteCount));
    }

    private async Task<StudentAcademicSummary> AcademicSummaryAsync(Student student, CancellationToken cancellationToken)
    {
        var lastTermGpa = await db.StudentTermResults.AsNoTracking()
            .Where(r => r.StudentId == student.Id)
            .OrderByDescending(r => r.Term.StartDate)
            .Select(r => (decimal?)r.TermGpa)
            .FirstOrDefaultAsync(cancellationToken);

        var thresholds = await db.GetThresholdsAsync(student.DepartmentId, cancellationToken);
        var currentTerm = await termCalendar.GetCurrentTermAsync(cancellationToken);
        var courses = currentTerm is null
            ? []
            : await db.StudentCourseEnrollments.AsNoTracking()
                .Where(e => e.StudentId == student.Id && e.TermId == currentTerm.Id)
                .OrderBy(e => e.Course.Code)
                .Select(e => new StudentCourseSummary(e.Course.Code, e.Course.Name, e.Course.Ects, e.AttemptNumber > 1,
                    e.AbsenceCount, e.AbsenceLimit,
                    AlertRules.IsAbsenceNearLimit(e.AbsenceCount, e.AbsenceLimit, thresholds.AbsenceMarginWeeks)))
                .ToListAsync(cancellationToken);

        var progress = (await curriculumProgress.CalculateAsync([student.Id], currentTerm, cancellationToken))[student.Id];

        var lastSync = await db.SyncRuns.AsNoTracking()
            .Where(r => r.Succeeded)
            .OrderByDescending(r => r.FinishedAt)
            .Select(r => (DateTime?)r.FinishedAt)
            .FirstOrDefaultAsync(cancellationToken);

        return new StudentAcademicSummary(
            student.ClassYear,
            student.Gpa,
            lastTermGpa,
            student.TotalEcts,
            progress.GraduationEcts,
            currentTerm is null ? null : TermLabels.Format(currentTerm.AcademicYear, currentTerm.Season),
            courses.Sum(c => c.Ects),
            courses,
            progress.HasCurriculum,
            progress.MandatoryCount,
            progress.MandatoryPassed,
            progress.Missing.Count,
            progress.Missing.Count(m => m.IsOverdue),
            lastSync);
    }
}
