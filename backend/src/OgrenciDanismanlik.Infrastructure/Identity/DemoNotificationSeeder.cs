using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Notifications;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;
using OgrenciDanismanlik.Infrastructure.Persistence;

namespace OgrenciDanismanlik.Infrastructure.Identity;

/// <summary>
/// YALNIZCA GELİŞTİRME İÇİN: demo danışman (ayse.kaya) ve demo öğrenci (220201034) için birkaç SAHTE bildirim ekler;
/// zil ilk açılışta boş görünmesin. Demo randevu ve belgeler doğrudan eklendiği için kendi bildirimlerini üretmez.
/// </summary>
internal static class DemoNotificationSeeder
{
    private const string DemoAdvisorEmailPrefix = "ayse.kaya@";
    private const string DemoStudentNumber = "220201034";

    public static async Task<int> SeedAsync(AppDbContext db, IAppClock clock)
    {
        if (await db.Notifications.AnyAsync())
        {
            return 0;
        }
        var advisor = await db.Advisors.FirstOrDefaultAsync(a => a.Email.StartsWith(DemoAdvisorEmailPrefix));
        var student = await db.Students.FirstOrDefaultAsync(s => s.StudentNumber == DemoStudentNumber);
        if (advisor is null || student is null)
        {
            return 0;
        }

        var now = clock.UtcNow;
        var today = clock.Today;
        var studentName = $"{student.FirstName} {student.LastName}";
        Notification New(NotificationText text, int? studentId, int? advisorId, int hoursAgo, bool read) => new()
        {
            RecipientStudentId = studentId,
            RecipientAdvisorId = advisorId,
            RelatedStudentId = student.Id,
            Type = text.Type,
            Title = text.Title,
            Body = text.Body,
            Link = text.Link,
            CreatedAt = now.AddHours(-hoursAgo),
            UpdatedAt = now.AddHours(-hoursAgo),
            ReadAt = read ? now.AddHours(-hoursAgo + 1) : null
        };

        var notifications = new List<Notification>
        {
            // Danışmana
            New(NotificationTexts.AppointmentRequested(studentName, today.AddDays(3), new TimeOnly(10, 40), MeetingTopic.AcademicStatus),
                null, advisor.Id, 2, read: false),
            New(NotificationTexts.DocumentUploaded(studentName, DocumentType.Other, isCorrectedVersion: false), null, advisor.Id, 20, read: false),
            New(NotificationTexts.AppointmentProposalAccepted(studentName, today.AddDays(4), new TimeOnly(14, 0)), null, advisor.Id, 50, read: true),
            // Öğrenciye
            New(NotificationTexts.AppointmentProposed(today.AddDays(5), new TimeOnly(14, 40)), student.Id, null, 6, read: false),
            New(NotificationTexts.DocumentCorrectionRequested(DocumentType.CourseExemption), student.Id, null, 72, read: true)
        };
        db.Notifications.AddRange(notifications);
        await db.SaveChangesAsync();
        return notifications.Count;
    }
}
