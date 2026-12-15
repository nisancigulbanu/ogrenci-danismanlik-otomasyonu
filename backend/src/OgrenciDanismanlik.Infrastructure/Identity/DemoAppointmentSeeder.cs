using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Appointments;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;
using OgrenciDanismanlik.Infrastructure.Persistence;

namespace OgrenciDanismanlik.Infrastructure.Identity;

/// <summary>
/// YALNIZCA GELİŞTİRME İÇİN: demo danışmana (ayse.kaya) bu ve sonraki dönem için haftalık müsaitlik ve birkaç SAHTE randevu ekler.
/// Tablolar boşsa çalışır; tarihler bugüne göre hesaplanır ki panelde her zaman bekleyen talep ve yaklaşan randevu görünsün.
/// </summary>
internal static class DemoAppointmentSeeder
{
    private const string DemoAdvisorEmailPrefix = "akaya@";
    private const string LegacyDemoAdvisorEmailPrefix = "ayse.kaya@";
    private const string DemoStudentNumber = "220201034";

    /// <summary>Tasarım 13'teki gibi her iş günü bir saatlik aralık.</summary>
    private static readonly AvailabilityWindow[] Windows =
    [
        new(DayOfWeek.Monday, new TimeOnly(10, 0), new TimeOnly(11, 0)),
        new(DayOfWeek.Tuesday, new TimeOnly(14, 0), new TimeOnly(15, 0)),
        new(DayOfWeek.Wednesday, new TimeOnly(14, 0), new TimeOnly(15, 0)),
        new(DayOfWeek.Thursday, new TimeOnly(13, 0), new TimeOnly(14, 0)),
        new(DayOfWeek.Friday, new TimeOnly(10, 0), new TimeOnly(11, 0))
    ];

    public static async Task<int> SeedAsync(AppDbContext db, IAppClock clock, int slotMinutes)
    {
        if (await db.AdvisorAvailabilities.AnyAsync() || await db.Appointments.AnyAsync())
        {
            return 0;
        }

        var advisor = await db.Advisors.FirstOrDefaultAsync(a =>
            a.Email.StartsWith(DemoAdvisorEmailPrefix) || a.Email.StartsWith(LegacyDemoAdvisorEmailPrefix));
        if (advisor is null)
        {
            return 0;
        }

        // Döneme göre müsaitlik (8.5): aynı program bu döneme ve bir sonraki döneme yazılır; demo randevuları dönem
        // sınırına denk gelse de müsait saatlerin içinde kalır
        var current = await AvailabilityService.CurrentTermAsync(db, clock, CancellationToken.None);
        db.AdvisorAvailabilities.AddRange(new[] { current, AvailabilityTermRules.Next(current) }.SelectMany(term =>
            Windows.Select(w => new AdvisorAvailability
            {
                AdvisorId = advisor.Id, AcademicYear = term.AcademicYear, Season = term.Season,
                DayOfWeek = w.DayOfWeek, StartTime = w.StartTime, EndTime = w.EndTime
            })));

        // Danışmanın aktif öğrencilerinden: önce Mehmet Yılmaz, sonra numara sırasıyla
        var studentIds = await db.AdvisorAssignments
            .Where(a => a.AdvisorId == advisor.Id && a.EndDate == null && a.Student.IsActive)
            .OrderBy(a => a.Student.StudentNumber == DemoStudentNumber ? 0 : 1).ThenBy(a => a.Student.StudentNumber)
            .Select(a => a.StudentId)
            .Take(5)
            .ToListAsync();
        if (studentIds.Count < 5)
        {
            await db.SaveChangesAsync();
            return 0;
        }

        var now = clock.LocalNow;
        var nowUtc = clock.UtcNow;
        var today = clock.Today;

        // Önümüzdeki iki haftanın, en az bir saat sonrasındaki müsait dilimleri
        var week = AppointmentRules.WeekStart(today);
        var future = AppointmentRules.GenerateSlots(Windows, week, slotMinutes)
            .Concat(AppointmentRules.GenerateSlots(Windows, week.AddDays(7), slotMinutes))
            .Where(s => s.Start > now.AddHours(1))
            .ToList();

        Appointment New(int studentId, SlotTime slot, AppointmentStatus status, MeetingType type, MeetingTopic topic,
            string? description, int createdDaysAgo, string? topicTitle = null) => new()
        {
            StudentId = studentId,
            AdvisorId = advisor.Id,
            Date = slot.Date,
            StartTime = slot.StartTime,
            EndTime = slot.EndTime,
            RequestedDate = slot.Date,
            RequestedStartTime = slot.StartTime,
            MeetingType = type,
            Topic = topic,
            TopicTitle = topic == MeetingTopic.Other ? topicTitle : null,
            Description = description,
            Status = status,
            CreatedAt = nowUtc.AddDays(-createdDaysAgo),
            RespondedAt = status == AppointmentStatus.Pending ? null : nowUtc.AddDays(-createdDaysAgo).AddHours(3)
        };

        SlotTime Past(int daysAgo, int hour) =>
            new(today.AddDays(-daysAgo), new TimeOnly(hour, 0), new TimeOnly(hour, 0).AddMinutes(slotMinutes));

        var (mehmet, second, third, fourth, fifth) = (studentIds[0], studentIds[1], studentIds[2], studentIds[3], studentIds[4]);
        var appointments = new List<Appointment>
        {
            // Bekleyen talepler (panelde "Bekleyen talepler")
            New(second, future[0], AppointmentStatus.Pending, MeetingType.InPerson, MeetingTopic.CourseSelection,
                "Gelecek dönem seçmeli ders seçimini konuşmak istiyorum.", createdDaysAgo: 2),
            New(third, future[4], AppointmentStatus.Pending, MeetingType.Online, MeetingTopic.Internship,
                "Staj belgesi onayı hakkında.", createdDaysAgo: 1),

            // Onaylı, yaklaşan randevular
            New(mehmet, future[2], AppointmentStatus.Approved, MeetingType.InPerson, MeetingTopic.AcademicStatus,
                "Hazırladığım haftalık çalışma planını göstermek istiyorum.", createdDaysAgo: 3),
            New(fourth, future[6], AppointmentStatus.Approved, MeetingType.Online, MeetingTopic.Other, null, createdDaysAgo: 4,
                topicTitle: "Çift anadal başvurusu"),

            // Sonuç bekleyen (saati geçmiş onaylı) ve tamamlanmış randevular
            New(fifth, Past(daysAgo: 1, hour: 10), AppointmentStatus.Approved, MeetingType.InPerson, MeetingTopic.AcademicStatus,
                null, createdDaysAgo: 5),
            New(mehmet, Past(daysAgo: 14, hour: 10), AppointmentStatus.Completed, MeetingType.InPerson, MeetingTopic.AcademicStatus,
                null, createdDaysAgo: 18)
        };

        // Danışmanın başka saat önerdiği talep ("Saat değişti → …" rozeti)
        var proposed = New(mehmet, future[8], AppointmentStatus.Proposed, MeetingType.Online, MeetingTopic.CourseSelection,
            "Ders kaydı öncesi kısa bir görüşme.", createdDaysAgo: 1);
        proposed.RequestedDate = future[1].Date;
        proposed.RequestedStartTime = future[1].StartTime;
        // Öğrencinin zorunlu bilgilendirme kutusunda "eski saat" (Salı revizyonu, madde 3)
        proposed.PreviousDate = future[1].Date;
        proposed.PreviousStartTime = future[1].StartTime;
        proposed.ResponseNote = "O saatte bölüm toplantım var; bu saat uygun mu?";
        appointments.Add(proposed);

        db.Appointments.AddRange(appointments);
        await db.SaveChangesAsync();
        return appointments.Count;
    }
}
