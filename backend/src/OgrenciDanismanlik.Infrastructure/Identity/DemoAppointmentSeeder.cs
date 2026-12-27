using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Appointments;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;
using OgrenciDanismanlik.Infrastructure.Persistence;

namespace OgrenciDanismanlik.Infrastructure.Identity;

/// <summary>
/// YALNIZCA GELİŞTİRME İÇİN: örnek kayıt yazılan danışmanlara bu ve sonraki dönem için haftalık müsaitlik ve kurgusal
/// randevular ekler. Tablolar boşsa çalışır; tarihler bugüne göre hesaplanır ki panelde her zaman bekleyen talep ve
/// yaklaşan randevu görünsün. Dört okuyan öğrencisi olmayan danışmana yalnızca müsaitlik yazılır.
/// </summary>
internal static class DemoAppointmentSeeder
{
    /// <summary>Tasarım 13'teki gibi her iş günü bir saatlik aralık.</summary>
    private static readonly AvailabilityWindow[] Windows =
    [
        new(DayOfWeek.Monday, new TimeOnly(10, 0), new TimeOnly(11, 0)),
        new(DayOfWeek.Tuesday, new TimeOnly(14, 0), new TimeOnly(15, 0)),
        new(DayOfWeek.Wednesday, new TimeOnly(14, 0), new TimeOnly(15, 0)),
        new(DayOfWeek.Thursday, new TimeOnly(13, 0), new TimeOnly(14, 0)),
        new(DayOfWeek.Friday, new TimeOnly(10, 0), new TimeOnly(11, 0))
    ];

    public static async Task<int> SeedAsync(AppDbContext db, IAppClock clock, int slotMinutes, IReadOnlyList<DemoAdvisor> advisors)
    {
        if (advisors.Count == 0 || await db.AdvisorAvailabilities.AnyAsync() || await db.Appointments.AnyAsync())
        {
            return 0;
        }

        // Döneme göre müsaitlik (8.5): aynı program bu döneme ve bir sonraki döneme yazılır; örnek randevular dönem
        // sınırına denk gelse de müsait saatlerin içinde kalır
        var current = await AvailabilityService.CurrentTermAsync(db, clock, CancellationToken.None);
        var appointments = new List<Appointment>();
        foreach (var advisor in advisors)
        {
            db.AdvisorAvailabilities.AddRange(new[] { current, AvailabilityTermRules.Next(current) }.SelectMany(term =>
                Windows.Select(w => new AdvisorAvailability
                {
                    AdvisorId = advisor.Advisor.Id, AcademicYear = term.AcademicYear, Season = term.Season,
                    DayOfWeek = w.DayOfWeek, StartTime = w.StartTime, EndTime = w.EndTime
                })));
            appointments.AddRange(Appointments(advisor, clock, slotMinutes));
        }

        db.Appointments.AddRange(appointments);
        await db.SaveChangesAsync();
        return appointments.Count;
    }

    private static List<Appointment> Appointments(DemoAdvisor advisor, IAppClock clock, int slotMinutes)
    {
        var picker = new DemoStudentPicker(advisor.Students.Where(s => s.IsStudying));
        // İlk öğrenci (hızlı giriş hesabı) birden çok randevuyla; staj konusu üst sınıf öğrencisine
        var first = picker.Next(_ => true);
        var internship = picker.Next(s => s.ClassYear >= 3) ?? picker.Next(_ => true);
        var courses = picker.Next(s => s.ClassYear >= 2) ?? picker.Next(_ => true);
        var past = picker.Next(_ => true);
        if (first is null || internship is null || courses is null || past is null)
        {
            return [];
        }
        var last = picker.Next(_ => true);

        var now = clock.LocalNow;
        var week = AppointmentRules.WeekStart(clock.Today);
        IEnumerable<SlotTime> Slots(int fromWeek, int count) => Enumerable.Range(fromWeek, count)
            .SelectMany(i => AppointmentRules.GenerateSlots(Windows, week.AddDays(7 * i), slotMinutes));

        // Üç haftanın, en az bir saat sonrasındaki müsait dilimleri; geçmişte en yeni dilim önce
        var future = Slots(0, 3).Where(s => s.Start > now.AddHours(1)).ToList();
        var previous = Slots(-3, 4).Where(s => s.End < now).Reverse().ToList();

        Appointment New(DemoStudent student, SlotTime slot, AppointmentStatus status, MeetingType type, MeetingTopic topic,
            string? description, int createdDaysAgo, string? topicTitle = null)
        {
            // Talep, randevu gününden önce açılmış olmalı
            var created = clock.UtcNow.AddDays(-createdDaysAgo - Math.Max(0, clock.Today.DayNumber - slot.Date.DayNumber));
            return new Appointment
            {
                StudentId = student.Id,
                AdvisorId = advisor.Advisor.Id,
                Date = slot.Date,
                StartTime = slot.StartTime,
                EndTime = slot.EndTime,
                RequestedDate = slot.Date,
                RequestedStartTime = slot.StartTime,
                MeetingType = type,
                Topic = topic,
                TopicTitle = topicTitle,
                Description = description,
                Status = status,
                CreatedAt = created,
                RespondedAt = status == AppointmentStatus.Pending ? null : created.AddHours(3)
            };
        }

        var appointments = new List<Appointment>
        {
            // Bekleyen talepler (panelde "Bekleyen talepler")
            New(courses, future[0], AppointmentStatus.Pending, MeetingType.InPerson, MeetingTopic.CourseSelection,
                "Gelecek dönem seçmeli ders seçimini konuşmak istiyorum.", createdDaysAgo: 2),
            New(internship, future[4], AppointmentStatus.Pending, MeetingType.Online, MeetingTopic.Internship,
                "Staj yeri ve gerekli belgeler hakkında bilgi almak istiyorum.", createdDaysAgo: 1),

            // Onaylı, yaklaşan randevu
            New(first, future[2], AppointmentStatus.Approved, MeetingType.InPerson, MeetingTopic.AcademicStatus,
                "Hazırladığım planı göstermek istiyorum.", createdDaysAgo: 3),

            // Sonuç bekleyen (saati geçmiş onaylı) ve tamamlanmış randevular
            New(past, previous[0], AppointmentStatus.Approved, MeetingType.InPerson, MeetingTopic.AcademicStatus,
                null, createdDaysAgo: 4),
            New(first, previous[Math.Min(18, previous.Count - 1)], AppointmentStatus.Completed, MeetingType.InPerson,
                MeetingTopic.AcademicStatus, null, createdDaysAgo: 4)
        };
        if (last is not null)
        {
            appointments.Add(New(last, future[6], AppointmentStatus.Approved, MeetingType.Online, MeetingTopic.Other, null,
                createdDaysAgo: 4, topicTitle: "Yandal programı hakkında bilgi"));
        }

        // Danışmanın başka saat önerdiği talep ("Saat değişti → …" rozeti)
        var proposed = New(first, future[8], AppointmentStatus.Proposed, MeetingType.Online, MeetingTopic.CourseSelection,
            "Ders kaydı öncesi kısa bir görüşme.", createdDaysAgo: 1);
        proposed.RequestedDate = future[1].Date;
        proposed.RequestedStartTime = future[1].StartTime;
        // Öğrencinin zorunlu bilgilendirme kutusunda "eski saat" (Salı revizyonu, madde 3)
        proposed.PreviousDate = future[1].Date;
        proposed.PreviousStartTime = future[1].StartTime;
        proposed.ResponseNote = "O saatte bölüm toplantım var; bu saat uygun mu?";
        appointments.Add(proposed);
        return appointments;
    }
}
