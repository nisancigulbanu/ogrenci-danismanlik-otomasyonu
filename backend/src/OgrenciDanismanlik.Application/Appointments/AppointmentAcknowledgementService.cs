using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Appointments;

/// <summary>Kutunun türü: randevu onaylandı ya da danışman saati değiştirdi (öğrencinin kabulü bekleniyor olabilir).</summary>
public enum AppointmentAcknowledgementKind
{
    Approved,
    Rescheduled
}

/// <summary>
/// Öğrencinin "Okudum, anladım" demeden geçemeyeceği bilgilendirme (Salı revizyonu, madde 3).
/// Rescheduled'da eski saat PreviousDate/PreviousStartTime'dadır; Status Proposed ise öğrenci yeni saati ayrıca
/// Randevularım'dan kabul eder ya da iptal eder.
/// </summary>
public sealed record AppointmentAcknowledgementItem(
    int Id,
    AppointmentAcknowledgementKind Kind,
    AppointmentStatus Status,
    string AdvisorName,
    MeetingType MeetingType,
    MeetingTopic Topic,
    string? TopicTitle,
    DateOnly Date,
    TimeOnly StartTime,
    TimeOnly EndTime,
    DateOnly? PreviousDate,
    TimeOnly? PreviousStartTime,
    string? ResponseNote);

public interface IAppointmentAcknowledgementService
{
    /// <summary>Öğrencinin henüz onaylamadığı, ileri tarihli onay / saat değişikliği bildirimleri (en eskisi önce).</summary>
    Task<ServiceResult<IReadOnlyList<AppointmentAcknowledgementItem>>> ListPendingAsync(CancellationToken cancellationToken = default);

    /// <summary>"Okudum, anladım": yalnızca öğrencinin kendi randevusu için.</summary>
    Task<ServiceResult<bool>> AcknowledgeAsync(int appointmentId, AcknowledgeAppointmentRequest request,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Öğrencinin kutuda gördüğü randevu saati. Kutu açıkken danışman saati yeniden değiştirdiyse onay reddedilir (409);
/// böylece öğrenci görmediği bir saati "okudum" demiş olmaz.
/// </summary>
public sealed record AcknowledgeAppointmentRequest(DateOnly Date, TimeOnly StartTime);

public class AppointmentAcknowledgementService(IApplicationDbContext db, ICurrentUser currentUser, IAppClock clock)
    : IAppointmentAcknowledgementService
{
    public async Task<ServiceResult<IReadOnlyList<AppointmentAcknowledgementItem>>> ListPendingAsync(
        CancellationToken cancellationToken = default)
    {
        if (CurrentStudentId() is not { } studentId)
        {
            return ServiceResult<IReadOnlyList<AppointmentAcknowledgementItem>>.Fail(ServiceError.Forbidden, "Yalnızca öğrenciler içindir.");
        }

        var now = clock.LocalNow;
        var today = DateOnly.FromDateTime(now);
        var rows = await db.Appointments.AsNoTracking()
            .Where(a => a.StudentId == studentId && a.StudentAcknowledgedAt == null && a.RespondedAt != null
                && (a.Status == AppointmentStatus.Approved || a.Status == AppointmentStatus.Proposed)
                && a.Date >= today)
            .OrderBy(a => a.RespondedAt).ThenBy(a => a.Id)
            .Select(a => new
            {
                a.Id, a.Status, a.MeetingType, a.Topic, a.TopicTitle, a.Date, a.StartTime, a.EndTime,
                a.PreviousDate, a.PreviousStartTime, a.ResponseNote,
                AdvisorName = a.Advisor.Title + " " + a.Advisor.FirstName + " " + a.Advisor.LastName
            })
            .ToListAsync(cancellationToken);

        // Bugünün geçmiş saatleri de elenir (veritabanında tarih ve saat ayrı tutulur)
        var items = rows
            .Where(a => a.Date.ToDateTime(a.StartTime) > now)
            .Select(a => new AppointmentAcknowledgementItem(
                a.Id,
                a.PreviousDate is null ? AppointmentAcknowledgementKind.Approved : AppointmentAcknowledgementKind.Rescheduled,
                a.Status, a.AdvisorName, a.MeetingType, a.Topic, a.TopicTitle, a.Date, a.StartTime, a.EndTime,
                a.PreviousDate, a.PreviousStartTime, a.ResponseNote))
            .ToList();
        return ServiceResult<IReadOnlyList<AppointmentAcknowledgementItem>>.Ok(items);
    }

    public async Task<ServiceResult<bool>> AcknowledgeAsync(int appointmentId, AcknowledgeAppointmentRequest request,
        CancellationToken cancellationToken = default)
    {
        if (CurrentStudentId() is not { } studentId)
        {
            return ServiceResult<bool>.Fail(ServiceError.Forbidden, "Yalnızca öğrenciler içindir.");
        }
        // Başka öğrencinin randevusu "bulunamadı" sayılır (varlığı da sızdırılmaz)
        var appointment = await db.Appointments.SingleOrDefaultAsync(a => a.Id == appointmentId && a.StudentId == studentId, cancellationToken);
        if (appointment is null)
        {
            return ServiceResult<bool>.Fail(ServiceError.NotFound, "Randevu bulunamadı.");
        }
        if (appointment.Date != request.Date || appointment.StartTime != request.StartTime)
        {
            return ServiceResult<bool>.Fail(ServiceError.Conflict,
                "Danışmanınız randevunun saatini az önce yeniden değiştirdi. Lütfen yeni saati inceleyin.");
        }
        appointment.StudentAcknowledgedAt ??= clock.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<bool>.Ok(true);
    }

    private int? CurrentStudentId() => currentUser.IsInRole(Roles.Student) ? currentUser.StudentId : null;
}
