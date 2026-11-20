using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Appointments;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Curricula;
using OgrenciDanismanlik.Application.Students;
using OgrenciDanismanlik.Application.Terms;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Dashboard;

public interface IAdvisorDashboardService
{
    Task<ServiceResult<AdvisorDashboard>> GetAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Danışman paneli. Öğrenciler IStudentAccessPolicy'den gelir (yalnızca aktif atanmış öğrenciler), pasif öğrenciler sayılmaz
/// (öğrenci listesinin varsayılanıyla aynı). "Dikkat" tanımı StudentAttention'dadır; liste ve panel aynı sayıyı verir.
/// Panel bir liste görünümüdür; audit log'a yazılmaz (öğrenci detayı açılınca yazılır).
/// </summary>
public class AdvisorDashboardService(
    IApplicationDbContext db,
    IStudentAccessPolicy accessPolicy,
    ICurrentUser currentUser,
    ICurriculumProgressCalculator curriculumProgress,
    ITermCalendar termCalendar,
    IAppClock clock) : IAdvisorDashboardService
{
    public async Task<ServiceResult<AdvisorDashboard>> GetAsync(CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsInRole(Roles.Advisor) || currentUser.AdvisorId is not { } advisorId)
        {
            return ServiceResult<AdvisorDashboard>.Fail(ServiceError.Forbidden, "Danışman panelini yalnızca danışmanlar görebilir.");
        }

        var today = clock.Today;
        var firstName = await db.Advisors.AsNoTracking()
            .Where(a => a.Id == advisorId)
            .Select(a => a.FirstName)
            .SingleAsync(cancellationToken);

        var students = accessPolicy.VisibleStudents().AsNoTracking().Where(s => s.IsActive);

        // Öğrenci sayısı ve sınıf aralığı (OBİS verisi)
        var classYears = await students.GroupBy(s => s.ClassYear).Select(g => new { ClassYear = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        // Dikkat gerektiren öğrencilerin tamamı (danışman başına en fazla birkaç yüz öğrenci); sıralama saf kuralla bellekte
        var attention = await students
            .Where(StudentAttention.RequiresAttention(db))
            .Select(s => new
            {
                s.Id, s.StudentNumber, s.FirstName, s.LastName, s.ClassYear, s.Gpa,
                LastMeetingDate = db.MeetingNotes.Where(n => n.StudentId == s.Id).Max(n => (DateOnly?)n.MeetingDate)
            })
            .ToListAsync(cancellationToken);
        var attentionIds = attention.Select(s => s.Id).ToList();

        // Kapanmamış uyarılar; ders tekrarında kaçıncı alış o anki ders kaydından okunur (K-33)
        var alerts = await db.Alerts.AsNoTracking()
            .Where(a => attentionIds.Contains(a.StudentId) && a.ResolvedAt == null)
            .Select(a => new
            {
                a.StudentId, a.Type, Undiscussed = a.DiscussedAt == null,
                Attempt = db.StudentCourseEnrollments
                    .Where(e => e.StudentId == a.StudentId && e.TermId == a.TermId && e.CourseId == a.CourseId)
                    .Select(e => (int?)e.AttemptNumber)
                    .FirstOrDefault()
            })
            .ToListAsync(cancellationToken);
        var alertsByStudent = alerts.ToLookup(a => a.StudentId);

        // Takip işareti: yalnızca en son görüşme notundaki geçerlidir
        var followUps = await students
            .Where(StudentAttention.LatestNoteRequiresFollowUp(db))
            .Select(s => new
            {
                s.Id, s.StudentNumber, s.FirstName, s.LastName,
                Note = db.MeetingNotes.Where(n => n.StudentId == s.Id)
                    .OrderByDescending(n => n.MeetingDate).ThenByDescending(n => n.Id)
                    .Select(n => new { n.NextMeetingDate, n.Topic })
                    .First()
            })
            .ToListAsync(cancellationToken);
        var followUpIds = followUps.Select(f => f.Id).ToHashSet();

        var ordered = AdvisorDashboardRules.OrderAttention(attention.Select(s => new DashboardStudent(
            s.Id, s.StudentNumber, s.FirstName, s.LastName, s.ClassYear, s.LastMeetingDate,
            followUpIds.Contains(s.Id),
            AdvisorDashboardRules.OrderAlertGroups(alertsByStudent[s.Id]
                .GroupBy(a => a.Type)
                .Select(g => new DashboardAlertGroup(
                    g.Key, g.Count(), g.Count(a => a.Undiscussed),
                    g.Key == AlertType.LowGpa ? s.Gpa : null,
                    g.Key == AlertType.CourseRepeat ? g.Max(a => a.Attempt) : null,
                    MissingCount: null))))));
        var top = await WithMissingCountsAsync(ordered.Take(AdvisorDashboardRules.ListLimit).ToList(), cancellationToken);

        var planned = AdvisorDashboardRules.OrderPlanned(followUps
            .Where(f => f.Note.NextMeetingDate is not null)
            .Select(f => new PlannedMeeting(f.Id, f.StudentNumber, f.FirstName, f.LastName, f.Note.NextMeetingDate!.Value,
                AdvisorDashboardRules.IsOverdue(f.Note.NextMeetingDate.Value, today), f.Note.Topic)));

        // Randevular (3.1): yalnızca bu danışmanın ve aktif öğrencilerinin randevuları
        var now = clock.LocalNow;
        var studentIds = students.Select(s => s.Id);
        var appointments = db.Appointments.AsNoTracking().Where(a => a.AdvisorId == advisorId && studentIds.Contains(a.StudentId));

        var pending = appointments.Where(a => a.Status == AppointmentStatus.Pending).Where(AppointmentQueries.NotStarted(now));
        var pendingCount = await pending.CountAsync(cancellationToken);
        var oldestPending = await pending.MinAsync(a => (DateTime?)a.CreatedAt, cancellationToken);
        var pendingTop = await ToDashboardAppointments(pending.OrderBy(a => a.CreatedAt).ThenBy(a => a.Id), AdvisorDashboardRules.PendingLimit)
            .ToListAsync(cancellationToken);

        var upcoming = appointments.Where(a => a.Status == AppointmentStatus.Approved).Where(AppointmentQueries.NotStarted(now));
        var upcomingCount = await upcoming.CountAsync(cancellationToken);
        var weekEnd = today.AddDays(6);
        var nextSevenDays = await upcoming.CountAsync(a => a.Date <= weekEnd, cancellationToken);
        var upcomingTop = await ToDashboardAppointments(upcoming.OrderBy(a => a.Date).ThenBy(a => a.StartTime), AdvisorDashboardRules.ListLimit)
            .ToListAsync(cancellationToken);

        return ServiceResult<AdvisorDashboard>.Ok(new AdvisorDashboard(
            firstName,
            today,
            classYears.Sum(c => c.Count),
            classYears.Count == 0 ? null : classYears.Min(c => c.ClassYear),
            classYears.Count == 0 ? null : classYears.Max(c => c.ClassYear),
            attention.Count,
            alerts.Select(a => a.Type).Distinct().Order().ToList(),
            followUps.Count,
            planned.Count(p => p.IsOverdue),
            top,
            planned.Count,
            planned.Take(AdvisorDashboardRules.ListLimit).ToList(),
            pendingCount,
            oldestPending,
            pendingTop,
            upcomingCount,
            nextSevenDays,
            upcomingTop));
    }

    private static IQueryable<DashboardAppointment> ToDashboardAppointments(IQueryable<Appointment> query, int limit) =>
        query.Take(limit).Select(a => new DashboardAppointment(
            a.Id, a.StudentId, a.Student.StudentNumber, a.Student.FirstName, a.Student.LastName,
            a.Date, a.StartTime, a.MeetingType, a.Topic, a.CreatedAt));

    /// <summary>
    /// Eksik ders rozetindeki sayı saklanmaz; yalnızca gösterilen öğrenciler için müfredattan canlı hesaplanır
    /// (uyarı detayıyla aynı kural: CurriculumRules.CountForAlert).
    /// </summary>
    private async Task<IReadOnlyList<DashboardStudent>> WithMissingCountsAsync(
        IReadOnlyList<DashboardStudent> students, CancellationToken cancellationToken)
    {
        var ids = students.Where(s => s.Alerts.Any(a => a.Type == AlertType.MissingMandatoryCourses)).Select(s => s.Id).ToList();
        if (ids.Count == 0)
        {
            return students;
        }
        var term = await termCalendar.GetCurrentTermAsync(cancellationToken);
        var progress = await curriculumProgress.CalculateAsync(ids, term, cancellationToken);
        return students.Select(s => !progress.TryGetValue(s.Id, out var p)
                ? s
                : s with
                {
                    Alerts = s.Alerts.Select(a => a.Type == AlertType.MissingMandatoryCourses
                        ? a with { MissingCount = CurriculumRules.CountForAlert(p.Missing) }
                        : a).ToList()
                })
            .ToList();
    }
}
