using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Notifications;
using OgrenciDanismanlik.Application.Students;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Appointments;

public interface IAppointmentService
{
    Task<ServiceResult<AppointmentSlots>> GetSlotsAsync(DateOnly? weekStart, CancellationToken cancellationToken = default);

    Task<ServiceResult<PagedResult<AppointmentItem>>> ListAsync(
        AppointmentView view, int? studentId, DateOnly? from, DateOnly? to, int page, int pageSize,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<AppointmentItem>> CreateAsync(CreateAppointmentRequest request, CancellationToken cancellationToken = default);
    Task<ServiceResult<AppointmentItem>> ApproveAsync(int id, CancellationToken cancellationToken = default);
    Task<ServiceResult<AppointmentItem>> RejectAsync(int id, AppointmentNoteRequest request, CancellationToken cancellationToken = default);
    Task<ServiceResult<AppointmentItem>> ProposeAsync(int id, ProposeAppointmentRequest request, CancellationToken cancellationToken = default);
    Task<ServiceResult<AppointmentItem>> AcceptAsync(int id, CancellationToken cancellationToken = default);
    Task<ServiceResult<AppointmentItem>> CancelAsync(int id, AppointmentNoteRequest request, CancellationToken cancellationToken = default);
    Task<ServiceResult<AppointmentItem>> CompleteAsync(int id, CancellationToken cancellationToken = default);
    Task<ServiceResult<AppointmentItem>> MarkNoShowAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Danışmanın bir dönemdeki müsaitliği verilen aralıklarla değişirse dışarıda kalacak, o döneme düşen randevular
    /// (kaydetmez). Dönem boşsa güncel dönem.
    /// </summary>
    Task<ServiceResult<AvailabilityImpact>> GetAvailabilityImpactAsync(
        AvailabilityRequest request, CancellationToken cancellationToken = default);
}

/// <summary>
/// Randevu sistemi (rapor F9, Senaryo 3). Yetki kuralları:
/// - Öğrenci yalnızca kendi randevularını görür; talebi yalnızca o anki aktif danışmanına açar (danışman istemciden alınmaz).
/// - Danışman yalnızca kendisine ait ve öğrencisi kendisine AKTİF atanmış randevuları görür ve yanıtlar
///   (IStudentAccessPolicy). Danışman değişince eski danışmanın erişimi biter, açık randevular iptal edilir.
/// - Bölüm ve sistem yöneticisi randevu verisi görmez.
/// Durum geçişleri ve çakışma kuralı AppointmentRules'tadır; çakışmanın son garantisi veritabanındaki unique index'tir.
/// </summary>
public class AppointmentService(
    IApplicationDbContext db,
    IStudentAccessPolicy accessPolicy,
    ICurrentUser currentUser,
    IAppClock clock,
    IOptions<AppointmentOptions> options,
    INotifier notifier) : IAppointmentService
{
    private const int MaxPageSize = 50;

    private int SlotMinutes => options.Value.SlotMinutes;
    private int HorizonDays => options.Value.BookingHorizonDays;

    // --- Dilimler ---

    public async Task<ServiceResult<AppointmentSlots>> GetSlotsAsync(DateOnly? weekStart, CancellationToken cancellationToken = default)
    {
        int? advisorId;
        var isStudent = false;
        if (currentUser.IsInRole(Roles.Student) && currentUser.StudentId is { } studentId)
        {
            isStudent = true;
            advisorId = await ActiveAdvisorIdAsync(studentId, cancellationToken);
        }
        else if (currentUser.IsInRole(Roles.Advisor) && currentUser.AdvisorId is { } ownId)
        {
            advisorId = ownId;
        }
        else
        {
            return Fail<AppointmentSlots>(ServiceError.Forbidden, "Randevu saatlerini yalnızca öğrenciler ve danışmanlar görebilir.");
        }

        var now = clock.LocalNow;
        var today = DateOnly.FromDateTime(now);
        var lastDay = today.AddDays(HorizonDays);
        var first = AppointmentRules.WeekStart(today);
        var last = AppointmentRules.WeekStart(lastDay);
        var week = AppointmentRules.WeekStart(weekStart ?? today);
        week = week < first ? first : week > last ? last : week;

        var openCount = isStudent ? await OpenRequestCountAsync(currentUser.StudentId!.Value, now, cancellationToken) : 0;
        if (advisorId is null)
        {
            return ServiceResult<AppointmentSlots>.Ok(new AppointmentSlots(
                week, first, last, SlotMinutes, null, [], openCount, AppointmentRules.MaxOpenRequests, CanRequest: false));
        }

        var advisor = await db.Advisors.AsNoTracking()
            .Where(a => a.Id == advisorId)
            .Select(a => new AppointmentAdvisorInfo(a.Title, a.FirstName, a.LastName, a.Email, a.Department.Name, a.Department.FacultyName))
            .SingleAsync(cancellationToken);

        var schedule = await AvailabilityService.LoadScheduleAsync(db, advisorId.Value, cancellationToken);
        var slots = AppointmentRules.GenerateSlots(schedule, week, SlotMinutes).Where(s => s.Date <= lastDay).ToList();
        var busy = await BusySlotsAsync(advisorId.Value, week, week.AddDays(6), exceptId: null, cancellationToken);

        var items = slots.Select(s => new SlotItem(s.Date, s.StartTime, s.EndTime, AppointmentRules.StateOf(s, now, busy))).ToList();

        // Hafta seçilmemişse ve bu haftanın tüm dilimleri geçmişse (ör. cuma akşamı) doğrudan sonraki hafta açılır
        if (weekStart is null && week < last && items.Count > 0 && slots.All(s => s.Start <= now))
        {
            return await GetSlotsAsync(week.AddDays(7), cancellationToken);
        }
        return ServiceResult<AppointmentSlots>.Ok(new AppointmentSlots(
            week, first, last, SlotMinutes, advisor, items, openCount, AppointmentRules.MaxOpenRequests,
            CanRequest: isStudent && AppointmentRules.CanOpenNewRequest(openCount)));
    }

    // --- Liste ---

    public async Task<ServiceResult<PagedResult<AppointmentItem>>> ListAsync(
        AppointmentView view, int? studentId, DateOnly? from, DateOnly? to, int page, int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (from is not null && to is not null && from > to)
        {
            return Fail<PagedResult<AppointmentItem>>(ServiceError.Validation, "Başlangıç tarihi bitiş tarihinden sonra olamaz.");
        }
        var (scope, failure) = await ScopeAsync(studentId, cancellationToken);
        if (failure is not null)
        {
            return failure;
        }
        // Tarih aralığı (iki uç dahil): randevu tarihine göre; görünüm filtresiyle birlikte uygulanır
        if (from is { } fromDate)
        {
            scope = scope!.Where(a => a.Date >= fromDate);
        }
        if (to is { } toDate)
        {
            scope = scope!.Where(a => a.Date <= toDate);
        }

        var now = clock.LocalNow;
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        if (view == AppointmentView.OutsideAvailability)
        {
            if (!currentUser.IsInRole(Roles.Advisor) || currentUser.AdvisorId is not { } ownAdvisorId)
            {
                return Fail<PagedResult<AppointmentItem>>(ServiceError.Forbidden, "Bu liste yalnızca danışmanlar içindir.");
            }
            var schedule = await AvailabilityService.LoadScheduleAsync(db, ownAdvisorId, cancellationToken);
            var outside = await OutsideAvailabilityAsync(scope!, schedule, null, now, cancellationToken);
            return ServiceResult<PagedResult<AppointmentItem>>.Ok(new PagedResult<AppointmentItem>(
                outside.Skip((page - 1) * pageSize).Take(pageSize).ToList(), outside.Count, page, pageSize));
        }

        var today = DateOnly.FromDateTime(now);
        var nowTime = TimeOnly.FromDateTime(now);
        var query = view switch
        {
            AppointmentView.Pending => scope!.Where(a => a.Status == AppointmentStatus.Pending).Where(AppointmentQueries.NotStarted(now))
                .OrderBy(a => a.CreatedAt).ThenBy(a => a.Id),
            AppointmentView.Proposed => scope!.Where(a => a.Status == AppointmentStatus.Proposed).Where(AppointmentQueries.NotStarted(now))
                .OrderBy(a => a.Date).ThenBy(a => a.StartTime),
            AppointmentView.Upcoming => scope!.Where(a => a.Status == AppointmentStatus.Approved).Where(AppointmentQueries.NotStarted(now))
                .OrderBy(a => a.Date).ThenBy(a => a.StartTime),
            AppointmentView.Outcome => scope!.Where(a => a.Status == AppointmentStatus.Approved).Where(AppointmentQueries.Started(now))
                .OrderBy(a => a.Date).ThenBy(a => a.StartTime),
            AppointmentView.Past => scope!
                .Where(a => a.Status == AppointmentStatus.Rejected || a.Status == AppointmentStatus.Cancelled
                    || a.Status == AppointmentStatus.Completed || a.Status == AppointmentStatus.NoShow
                    || ((a.Status == AppointmentStatus.Pending || a.Status == AppointmentStatus.Proposed)
                        && (a.Date < today || (a.Date == today && a.StartTime <= nowTime))))
                .OrderByDescending(a => a.Date).ThenByDescending(a => a.StartTime),
            _ => scope!.OrderByDescending(a => a.Date).ThenByDescending(a => a.StartTime)
        };

        var total = await query.CountAsync(cancellationToken);
        var entities = await query.ThenByDescending(a => a.Id)
            .Include(a => a.Student).Include(a => a.Advisor)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);

        var items = entities.Select(a => ToItem(a, now)).ToList();
        return ServiceResult<PagedResult<AppointmentItem>>.Ok(new PagedResult<AppointmentItem>(items, total, page, pageSize));
    }

    // --- Talep ---

    public async Task<ServiceResult<AppointmentItem>> CreateAsync(CreateAppointmentRequest request, CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsInRole(Roles.Student) || currentUser.StudentId is not { } studentId)
        {
            return Fail<AppointmentItem>(ServiceError.Forbidden, "Randevu talebini yalnızca öğrenciler oluşturabilir.");
        }
        if (ValidateDetails(request) is { } detailError)
        {
            return Fail<AppointmentItem>(ServiceError.Validation, detailError);
        }
        if (await ActiveAdvisorIdAsync(studentId, cancellationToken) is not { } advisorId)
        {
            return Fail<AppointmentItem>(ServiceError.Forbidden, "Atanmış danışmanınız olmadığı için randevu talebi gönderemezsiniz.");
        }

        var now = clock.LocalNow;
        if (!AppointmentRules.CanOpenNewRequest(await OpenRequestCountAsync(studentId, now, cancellationToken)))
        {
            return Fail<AppointmentItem>(ServiceError.Validation,
                $"Aynı anda en fazla {AppointmentRules.MaxOpenRequests} açık talebiniz olabilir. Yeni talep için mevcut taleplerinizin yanıtlanmasını bekleyin veya birini iptal edin.");
        }
        var slotFailure = await CheckSlotAsync(advisorId, request.Date, request.StartTime, exceptId: null, now, cancellationToken);
        if (slotFailure is not null)
        {
            return slotFailure;
        }

        var appointment = new Appointment
        {
            StudentId = studentId,
            AdvisorId = advisorId,
            Date = request.Date,
            StartTime = request.StartTime,
            EndTime = request.StartTime.AddMinutes(SlotMinutes),
            RequestedDate = request.Date,
            RequestedStartTime = request.StartTime,
            MeetingType = request.MeetingType,
            Topic = request.Topic,
            TopicTitle = AppointmentRules.TopicTitleFor(request.Topic, request.TopicTitle),
            Description = AppointmentRules.Normalize(request.Description),
            Status = AppointmentStatus.Pending,
            CreatedAt = clock.UtcNow
        };
        db.Appointments.Add(appointment);
        // Bildirim aynı SaveChanges ile kaydedilir: talep kaydedilemezse (ör. dilim az önce doldu) bildirim de oluşmaz
        await notifier.AppointmentRequestedAsync(appointment, cancellationToken);
        if (await SaveAsync(cancellationToken) is { } saveFailure)
        {
            return saveFailure;
        }
        return await LoadItemAsync(appointment.Id, cancellationToken);
    }

    // --- Danışmanın yanıtları ---

    public Task<ServiceResult<AppointmentItem>> ApproveAsync(int id, CancellationToken cancellationToken = default) =>
        TransitionAsync(id, AppointmentAction.Approve, AppointmentActor.Advisor, cancellationToken);

    public Task<ServiceResult<AppointmentItem>> RejectAsync(int id, AppointmentNoteRequest request, CancellationToken cancellationToken = default)
    {
        if (TooLong(request.Note))
        {
            return Task.FromResult(NoteTooLong());
        }
        return TransitionAsync(id, AppointmentAction.Reject, AppointmentActor.Advisor, cancellationToken,
            a => a.ResponseNote = AppointmentRules.Normalize(request.Note));
    }

    public async Task<ServiceResult<AppointmentItem>> ProposeAsync(
        int id, ProposeAppointmentRequest request, CancellationToken cancellationToken = default)
    {
        if (TooLong(request.Note))
        {
            return NoteTooLong();
        }
        var (appointment, failure) = await FindForActionAsync(id, AppointmentAction.Propose, AppointmentActor.Advisor, cancellationToken);
        if (failure is not null)
        {
            return failure;
        }
        if (appointment!.Status == AppointmentStatus.Approved && AppointmentRules.Normalize(request.Note) is null)
        {
            // Onaylı randevunun saati değişiyor (müsaitlik dışında kaldı): öğrenci nedenini bilmeli
            return Fail<AppointmentItem>(ServiceError.Validation, "Onaylı bir randevuya yeni saat önerirken öğrenciye bir açıklama yazın.");
        }
        if (appointment.Date == request.Date && appointment.StartTime == request.StartTime)
        {
            return Fail<AppointmentItem>(ServiceError.Validation, "Önerilen saat, talep edilen saatle aynı. Bu saati onaylayabilirsiniz.");
        }
        var slotFailure = await CheckSlotAsync(appointment.AdvisorId, request.Date, request.StartTime, appointment.Id, clock.LocalNow, cancellationToken);
        if (slotFailure is not null)
        {
            return slotFailure;
        }

        // Eski saat, öğrencinin zorunlu bilgilendirme kutusunda gösterilir (Salı revizyonu, madde 3)
        appointment.PreviousDate = appointment.Date;
        appointment.PreviousStartTime = appointment.StartTime;
        appointment.Date = request.Date;
        appointment.StartTime = request.StartTime;
        appointment.EndTime = request.StartTime.AddMinutes(SlotMinutes);
        appointment.ResponseNote = AppointmentRules.Normalize(request.Note);
        return await ApplyAsync(appointment, AppointmentAction.Propose, AppointmentActor.Advisor, cancellationToken);
    }

    // --- Öğrencinin yanıtları ---

    public Task<ServiceResult<AppointmentItem>> AcceptAsync(int id, CancellationToken cancellationToken = default) =>
        TransitionAsync(id, AppointmentAction.Accept, AppointmentActor.Student, cancellationToken);

    public async Task<ServiceResult<AppointmentItem>> CancelAsync(int id, AppointmentNoteRequest request, CancellationToken cancellationToken = default)
    {
        var actor = currentUser.IsInRole(Roles.Advisor) ? AppointmentActor.Advisor : AppointmentActor.Student;
        var note = AppointmentRules.Normalize(request.Note);
        if (TooLong(note))
        {
            return NoteTooLong();
        }
        if (actor == AppointmentActor.Advisor && note is null)
        {
            return Fail<AppointmentItem>(ServiceError.Validation, "Onaylı bir randevuyu iptal ederken öğrenciye bir açıklama yazın.");
        }
        return await TransitionAsync(id, AppointmentAction.Cancel, actor, cancellationToken, a =>
        {
            a.CancelledByRole = actor == AppointmentActor.Advisor ? Roles.Advisor : Roles.Student;
            // Öğrencinin iptal açıklaması isteğe bağlıdır; boşsa danışmanın önceki notu (ör. öneri notu) korunur
            if (note is not null)
            {
                a.ResponseNote = note;
            }
        });
    }

    // --- Sonuç ---

    public Task<ServiceResult<AppointmentItem>> CompleteAsync(int id, CancellationToken cancellationToken = default) =>
        TransitionAsync(id, AppointmentAction.Complete, AppointmentActor.Advisor, cancellationToken);

    public Task<ServiceResult<AppointmentItem>> MarkNoShowAsync(int id, CancellationToken cancellationToken = default) =>
        TransitionAsync(id, AppointmentAction.NoShow, AppointmentActor.Advisor, cancellationToken);

    // --- Ortak akış ---

    private async Task<ServiceResult<AppointmentItem>> TransitionAsync(
        int id, AppointmentAction action, AppointmentActor actor, CancellationToken cancellationToken, Action<Appointment>? change = null)
    {
        var (appointment, failure) = await FindForActionAsync(id, action, actor, cancellationToken);
        if (failure is not null)
        {
            return failure;
        }
        change?.Invoke(appointment!);
        return await ApplyAsync(appointment!, action, actor, cancellationToken);
    }

    private async Task<ServiceResult<AppointmentItem>> ApplyAsync(
        Appointment appointment, AppointmentAction action, AppointmentActor actor, CancellationToken cancellationToken)
    {
        var nowUtc = clock.UtcNow;
        appointment.Status = AppointmentRules.TargetStatus(action);
        appointment.UpdatedAt = nowUtc;
        if (action is AppointmentAction.Approve or AppointmentAction.Reject or AppointmentAction.Propose)
        {
            appointment.RespondedAt = nowUtc;
        }
        // Onay ve saat değişikliği öğrenciye kapatılamayan bir kutuyla bildirilir; öğrenci kendisi yanıtlayınca
        // (öneriyi kabul) zaten bilgisi vardır (Salı revizyonu, madde 3)
        if (action is AppointmentAction.Approve or AppointmentAction.Propose)
        {
            appointment.StudentAcknowledgedAt = null;
        }
        else if (action == AppointmentAction.Accept)
        {
            appointment.StudentAcknowledgedAt = nowUtc;
        }
        await notifier.AppointmentChangedAsync(appointment, action, actor, cancellationToken);
        if (await SaveAsync(cancellationToken) is { } saveFailure)
        {
            return saveFailure;
        }
        return await LoadItemAsync(appointment.Id, cancellationToken);
    }

    /// <summary>
    /// Randevuyu bulur ve işlemi yapabilecek kişi olduğunu denetler: rol, randevunun tarafı olmak (öğrenci kendisi;
    /// danışman randevunun danışmanı ve öğrencinin aktif danışmanı) ve durum geçişinin izinli olması.
    /// </summary>
    private async Task<(Appointment? Appointment, ServiceResult<AppointmentItem>? Failure)> FindForActionAsync(
        int id, AppointmentAction action, AppointmentActor actor, CancellationToken cancellationToken)
    {
        var roleOk = actor == AppointmentActor.Advisor
            ? currentUser.IsInRole(Roles.Advisor) && currentUser.AdvisorId is not null
            : currentUser.IsInRole(Roles.Student) && currentUser.StudentId is not null;
        if (!roleOk)
        {
            return (null, Fail<AppointmentItem>(ServiceError.Forbidden, ActorMessage(actor)));
        }

        var appointment = await db.Appointments.SingleOrDefaultAsync(a => a.Id == id, cancellationToken);
        if (appointment is null)
        {
            return (null, Fail<AppointmentItem>(ServiceError.NotFound, "Randevu bulunamadı."));
        }
        if (await CheckAccessAsync(appointment, cancellationToken) is { } denied)
        {
            return (null, denied);
        }

        var now = clock.LocalNow;
        var start = appointment.Date.ToDateTime(appointment.StartTime);
        // Onaylı randevuya yeni saat önerisi yalnızca randevu danışmanın müsait saatlerinin dışında kaldıysa açılır
        var outsideAvailability = action == AppointmentAction.Propose && appointment.Status == AppointmentStatus.Approved
            && !AppointmentRules.IsWithinAvailability(appointment.Date, appointment.StartTime,
                await AvailabilityService.LoadScheduleAsync(db, appointment.AdvisorId, cancellationToken), SlotMinutes);
        if (!AppointmentRules.CanTransition(appointment.Status, action, actor, start, now, outsideAvailability))
        {
            return (null, Fail<AppointmentItem>(ServiceError.Conflict, TransitionMessage(action, start <= now)));
        }
        return (appointment, null);
    }

    /// <summary>Öğrenci yalnızca kendi randevusuna; danışman yalnızca kendi randevusuna ve aktif öğrencisine erişir.</summary>
    private async Task<ServiceResult<AppointmentItem>?> CheckAccessAsync(Appointment appointment, CancellationToken cancellationToken)
    {
        var access = await accessPolicy.CheckDetailAccessAsync(appointment.StudentId, cancellationToken);
        if (access != StudentAccessResult.Allowed
            || (currentUser.IsInRole(Roles.Advisor) && appointment.AdvisorId != currentUser.AdvisorId))
        {
            return Fail<AppointmentItem>(ServiceError.Forbidden, "Bu randevuya erişim yetkiniz yok.");
        }
        return null;
    }

    /// <summary>Kullanıcının görebileceği randevular: öğrenci → kendisi; danışman → kendisine ait ve öğrencisi aktif atanmış.</summary>
    private async Task<(IQueryable<Appointment>? Scope, ServiceResult<PagedResult<AppointmentItem>>? Failure)> ScopeAsync(
        int? studentId, CancellationToken cancellationToken)
    {
        IQueryable<Appointment> scope;
        if (currentUser.IsInRole(Roles.Student) && currentUser.StudentId is { } ownStudentId)
        {
            scope = db.Appointments.AsNoTracking().Where(a => a.StudentId == ownStudentId);
        }
        else if (currentUser.IsInRole(Roles.Advisor) && currentUser.AdvisorId is { } advisorId)
        {
            var visible = accessPolicy.VisibleStudents();
            scope = db.Appointments.AsNoTracking().Where(a => a.AdvisorId == advisorId && visible.Any(s => s.Id == a.StudentId));
        }
        else if (currentUser.IsInRole(Roles.DepartmentAdmin) && studentId is not null)
        {
            // Bölüm yetkilisi yalnızca öğrenci detayından, tek öğrencinin randevularını salt okunur görür (bölüm sınırı aşağıda)
            scope = db.Appointments.AsNoTracking();
        }
        else
        {
            return (null, Fail<PagedResult<AppointmentItem>>(ServiceError.Forbidden, "Randevuları yalnızca öğrenciler ve danışmanlar görebilir."));
        }

        if (studentId is { } filter)
        {
            var access = await accessPolicy.CheckDetailAccessAsync(filter, cancellationToken);
            if (access == StudentAccessResult.NotFound)
            {
                return (null, Fail<PagedResult<AppointmentItem>>(ServiceError.NotFound, "Öğrenci bulunamadı."));
            }
            if (access == StudentAccessResult.Forbidden)
            {
                return (null, Fail<PagedResult<AppointmentItem>>(ServiceError.Forbidden, "Bu öğrencinin randevularına erişim yetkiniz yok."));
            }
            scope = scope.Where(a => a.StudentId == filter);
        }
        return (scope, null);
    }

    /// <summary>Saat danışmanın müsait dilimlerinden biri mi, gelecekte mi ve boş mu?</summary>
    private async Task<ServiceResult<AppointmentItem>?> CheckSlotAsync(
        int advisorId, DateOnly date, TimeOnly startTime, int? exceptId, DateTime now, CancellationToken cancellationToken)
    {
        var schedule = await AvailabilityService.LoadScheduleAsync(db, advisorId, cancellationToken);
        if (AppointmentRules.ValidateSlot(date, startTime, schedule, SlotMinutes, now, HorizonDays) is { } error)
        {
            return Fail<AppointmentItem>(ServiceError.Validation, error);
        }
        var slot = new SlotTime(date, startTime, startTime.AddMinutes(SlotMinutes));
        var busy = await BusySlotsAsync(advisorId, date, date, exceptId, cancellationToken);
        return AppointmentRules.IsTaken(slot, busy)
            ? Fail<AppointmentItem>(ServiceError.Conflict, "Bu saat dolu. Lütfen başka bir saat seçin.")
            : null;
    }

    /// <summary>Danışmanın verilen günler arasında dilimi tutan randevuları.</summary>
    private async Task<IReadOnlyCollection<SlotTime>> BusySlotsAsync(
        int advisorId, DateOnly from, DateOnly to, int? exceptId, CancellationToken cancellationToken)
    {
        var rows = await db.Appointments.AsNoTracking()
            .Where(a => a.AdvisorId == advisorId && a.Date >= from && a.Date <= to && a.Id != exceptId)
            .Where(AppointmentQueries.HoldsSlot())
            .Select(a => new { a.Date, a.StartTime, a.EndTime })
            .ToListAsync(cancellationToken);
        return rows.Select(r => new SlotTime(r.Date, r.StartTime, r.EndTime)).ToList();
    }

    private Task<int> OpenRequestCountAsync(int studentId, DateTime now, CancellationToken cancellationToken) =>
        db.Appointments
            .Where(a => a.StudentId == studentId)
            .Where(AppointmentQueries.IsOpen())
            .Where(AppointmentQueries.NotStarted(now))
            .CountAsync(cancellationToken);

    private Task<int?> ActiveAdvisorIdAsync(int studentId, CancellationToken cancellationToken) =>
        db.AdvisorAssignments.AsNoTracking()
            .Where(a => a.StudentId == studentId && a.EndDate == null)
            .Select(a => (int?)a.AdvisorId)
            .SingleOrDefaultAsync(cancellationToken);

    /// <summary>Kaydeder; dilim yarışı (unique index) ve eşzamanlı değişiklik (rowversion) 409 olarak döner.</summary>
    private async Task<ServiceResult<AppointmentItem>?> SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return null;
        }
        catch (DbUpdateConcurrencyException)
        {
            return Fail<AppointmentItem>(ServiceError.Conflict, "Randevu bu sırada değiştirildi. Sayfayı yenileyip tekrar deneyin.");
        }
        catch (DbUpdateException)
        {
            return Fail<AppointmentItem>(ServiceError.Conflict, "Bu saat az önce doldu. Lütfen başka bir saat seçin.");
        }
    }

    private async Task<ServiceResult<AppointmentItem>> LoadItemAsync(int id, CancellationToken cancellationToken)
    {
        var appointment = await db.Appointments.AsNoTracking()
            .Include(a => a.Student).Include(a => a.Advisor)
            .SingleAsync(a => a.Id == id, cancellationToken);
        return ServiceResult<AppointmentItem>.Ok(ToItem(appointment, clock.LocalNow));
    }

    // --- Müsaitlik dışında kalan randevular ---

    public async Task<ServiceResult<AvailabilityImpact>> GetAvailabilityImpactAsync(
        AvailabilityRequest request, CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsInRole(Roles.Advisor) || currentUser.AdvisorId is not { } advisorId)
        {
            return Fail<AvailabilityImpact>(ServiceError.Forbidden, "Müsait saatlerini yalnızca danışmanlar düzenleyebilir.");
        }
        var current = await AvailabilityService.CurrentTermAsync(db, clock, cancellationToken);
        var (term, termError) = AvailabilityService.ResolveEditableTerm(request.AcademicYear, request.Season, current);
        if (termError is not null)
        {
            return Fail<AvailabilityImpact>(ServiceError.Validation, termError);
        }
        var windows = request.Windows ?? [];
        if (AppointmentRules.ValidateAvailability(windows, SlotMinutes) is { } error)
        {
            return Fail<AvailabilityImpact>(ServiceError.Validation, error);
        }
        // Yalnızca o dönemin programı yerine yenisi konur; diğer dönemlere düşen randevular bu değişiklikten etkilenmez
        var schedule = (await AvailabilityService.LoadScheduleAsync(db, advisorId, cancellationToken)).With(term!, windows);
        var (scope, _) = await ScopeAsync(null, cancellationToken);
        var outside = await OutsideAvailabilityAsync(scope!, schedule, term, clock.LocalNow, cancellationToken);
        return ServiceResult<AvailabilityImpact>.Ok(new AvailabilityImpact(outside));
    }

    /// <summary>
    /// Kapsamdaki başlamamış bekleyen / önerilmiş / onaylı randevulardan, tarihinin dönemindeki programın dışında kalanlar,
    /// en yakını önce (onlyTerm verilirse yalnızca o döneme düşenler). Danışmanın randevu sayısı küçük olduğundan
    /// denetim bellekte yapılır.
    /// </summary>
    private async Task<IReadOnlyList<AppointmentItem>> OutsideAvailabilityAsync(
        IQueryable<Appointment> scope, AvailabilitySchedule schedule, AvailabilityTermKey? onlyTerm, DateTime now,
        CancellationToken cancellationToken)
    {
        var candidates = await scope
            .Where(AppointmentQueries.HoldsSlot())
            .Where(AppointmentQueries.NotStarted(now))
            .Include(a => a.Student).Include(a => a.Advisor)
            .OrderBy(a => a.Date).ThenBy(a => a.StartTime).ThenBy(a => a.Id)
            .ToListAsync(cancellationToken);
        return candidates
            .Where(a => onlyTerm is null || schedule.TermOf(a.Date) == onlyTerm)
            .Where(a => !AppointmentRules.IsWithinAvailability(a.Date, a.StartTime, schedule, SlotMinutes))
            .Select(a => ToItem(a, now, outsideAvailability: true))
            .ToList();
    }

    private AppointmentItem ToItem(Appointment a, DateTime now, bool outsideAvailability = false)
    {
        var start = a.Date.ToDateTime(a.StartTime);
        var actor = currentUser.IsInRole(Roles.Advisor) ? AppointmentActor.Advisor : AppointmentActor.Student;
        // Bölüm yetkilisi randevuları salt okunur görür; hiçbir işlem butonu açılmaz
        var readOnly = !currentUser.IsInRole(Roles.Advisor) && !currentUser.IsInRole(Roles.Student);
        bool Can(AppointmentAction action) =>
            !readOnly && AppointmentRules.CanTransition(a.Status, action, actor, start, now, outsideAvailability);

        return new AppointmentItem(
            a.Id,
            a.StudentId,
            a.Student.StudentNumber,
            a.Student.FirstName,
            a.Student.LastName,
            $"{a.Advisor.Title} {a.Advisor.FirstName} {a.Advisor.LastName}",
            a.Date,
            a.StartTime,
            a.EndTime,
            a.RequestedDate,
            a.RequestedStartTime,
            a.Date != a.RequestedDate || a.StartTime != a.RequestedStartTime,
            a.MeetingType,
            a.Topic,
            a.TopicTitle,
            a.Description,
            a.ResponseNote,
            a.Status,
            AppointmentRules.EffectiveStatus(a.Status, start, now),
            a.CancelledByRole,
            a.CreatedAt,
            a.RespondedAt,
            Can(AppointmentAction.Approve),
            Can(AppointmentAction.Reject),
            Can(AppointmentAction.Propose),
            Can(AppointmentAction.Accept),
            Can(AppointmentAction.Cancel),
            Can(AppointmentAction.Complete) || Can(AppointmentAction.NoShow));
    }

    private static string? ValidateDetails(CreateAppointmentRequest request)
    {
        if (request.MeetingType is not (MeetingType.InPerson or MeetingType.Online))
        {
            return "Görüşme türü yüz yüze veya online olmalıdır.";
        }
        if (!Enum.IsDefined(request.Topic))
        {
            return "Geçerli bir görüşme konusu seçin.";
        }
        if (AppointmentRules.ValidateTopicTitle(request.Topic, request.TopicTitle) is { } titleError)
        {
            return titleError;
        }
        return TooLong(request.Description)
            ? $"Açıklama en fazla {AppointmentRules.DescriptionMaxLength} karakter olabilir."
            : null;
    }

    private static bool TooLong(string? text) => text is not null && text.Trim().Length > AppointmentRules.ResponseNoteMaxLength;

    private static ServiceResult<AppointmentItem> NoteTooLong() =>
        Fail<AppointmentItem>(ServiceError.Validation, $"Açıklama en fazla {AppointmentRules.ResponseNoteMaxLength} karakter olabilir.");

    private static string ActorMessage(AppointmentActor actor) => actor == AppointmentActor.Advisor
        ? "Bu işlemi yalnızca randevunun danışmanı yapabilir."
        : "Bu işlemi yalnızca randevuyu talep eden öğrenci yapabilir.";

    private static string TransitionMessage(AppointmentAction action, bool started) => (action, started) switch
    {
        (AppointmentAction.Complete or AppointmentAction.NoShow, false) =>
            "Randevu saati henüz gelmedi; \"tamamlandı\" veya \"gelmedi\" işareti randevu başladıktan sonra verilebilir.",
        (_, true) when action is not (AppointmentAction.Complete or AppointmentAction.NoShow) =>
            "Randevu saati geçtiği için bu işlem yapılamaz.",
        _ => "Randevunun şu anki durumunda bu işlem yapılamaz."
    };

    private static ServiceResult<T> Fail<T>(ServiceError error, string message) => ServiceResult<T>.Fail(error, message);
}
