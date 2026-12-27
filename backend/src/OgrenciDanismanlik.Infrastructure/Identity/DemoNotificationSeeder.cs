using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Notifications;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;
using OgrenciDanismanlik.Infrastructure.Persistence;

namespace OgrenciDanismanlik.Infrastructure.Identity;

/// <summary>
/// YALNIZCA GELİŞTİRME İÇİN: örnek kayıt yazılan danışmanlar ve ilk öğrencileri için kurgusal bildirimler ekler;
/// zil ilk açılışta boş görünmesin. Örnek randevu ve belgeler Notifier'dan geçmeden doğrudan eklendiği için bildirimler
/// burada, o kayıtlardan üretilir: tarih, saat ve ad gerçek kayıtla aynıdır; metinler gerçek akıştaki NotificationTexts
/// fonksiyonlarıyla yazılır (serbest açıklama ve notlar bildirime girmez). Bu yüzden randevu ve belge seed'inden SONRA çalışır.
/// Kaynak kaydı olmayan bildirim eklenmez.
/// </summary>
internal static class DemoNotificationSeeder
{
    public static async Task<int> SeedAsync(AppDbContext db, IAppClock clock, IReadOnlyList<DemoAdvisor> advisors)
    {
        if (await db.Notifications.AnyAsync())
        {
            return 0;
        }
        var notifications = new List<Notification>();
        foreach (var advisor in advisors)
        {
            if (advisor.Students.FirstOrDefault(s => s.IsStudying) is { } student)
            {
                notifications.AddRange(await ForAdvisorAsync(db, clock, advisor.Advisor, student.Id));
            }
        }
        db.Notifications.AddRange(notifications);
        await db.SaveChangesAsync();
        return notifications.Count;
    }

    private static async Task<List<Notification>> ForAdvisorAsync(AppDbContext db, IAppClock clock, Advisor advisor, int studentId)
    {
        var today = clock.Today;
        var advisorName = $"{advisor.Title} {advisor.FirstName} {advisor.LastName}";
        Notification New(NotificationText text, int relatedStudentId, int? recipientStudentId, int? recipientAdvisorId, DateTime createdAt, bool read) => new()
        {
            RecipientStudentId = recipientStudentId,
            RecipientAdvisorId = recipientAdvisorId,
            RelatedStudentId = relatedStudentId,
            Type = text.Type,
            Title = text.Title,
            Body = text.Body,
            Link = text.Link,
            CreatedAt = createdAt,
            UpdatedAt = createdAt,
            ReadAt = read ? createdAt.AddHours(1) : null
        };

        var notifications = new List<Notification>();

        // Danışmana: bekleyen her talep (yalnızca en yenisi okunmamış)
        var pending = await db.Appointments.AsNoTracking()
            .Where(a => a.AdvisorId == advisor.Id && a.Status == AppointmentStatus.Pending)
            .OrderByDescending(a => a.CreatedAt)
            .Select(a => new { a.StudentId, a.Date, a.StartTime, a.Topic, a.CreatedAt, Name = a.Student.FirstName + " " + a.Student.LastName })
            .ToListAsync();
        notifications.AddRange(pending.Select((a, i) => New(NotificationTexts.AppointmentRequested(a.Name, a.Date, a.StartTime, a.Topic),
            a.StudentId, null, advisor.Id, a.CreatedAt, read: i > 0)));

        // Danışmana: öğrencilerinin en yeni bekleyen belgesi
        var upload = await db.Documents.AsNoTracking()
            .Where(d => d.Status == DocumentStatus.Pending
                && d.Student.AdvisorAssignments.Any(x => x.AdvisorId == advisor.Id && x.EndDate == null))
            .OrderByDescending(d => d.UploadedAt)
            .Select(d => new { d.StudentId, d.Type, CategoryName = d.DocumentCategory == null ? null : d.DocumentCategory.Name, IsCorrected = d.ReplacesDocumentId != null, d.UploadedAt, Name = d.Student.FirstName + " " + d.Student.LastName })
            .FirstOrDefaultAsync();
        if (upload is not null)
        {
            notifications.Add(New(NotificationTexts.DocumentUploaded(upload.Name, NotificationTexts.DocumentLabel(upload.Type, upload.CategoryName), upload.IsCorrected),
                upload.StudentId, null, advisor.Id, upload.UploadedAt, read: false));
        }

        // Öğrenciye: danışmanın önerdiği saat (onay bekliyor)
        var proposed = await db.Appointments.AsNoTracking()
            .Where(a => a.StudentId == studentId && a.Status == AppointmentStatus.Proposed)
            .OrderByDescending(a => a.RespondedAt)
            .FirstOrDefaultAsync();
        if (proposed is not null)
        {
            notifications.Add(New(NotificationTexts.AppointmentProposed(proposed.Date, proposed.StartTime),
                studentId, studentId, null, proposed.RespondedAt ?? proposed.CreatedAt, read: false));
        }

        // Öğrenciye: onaylanan en yakın randevu (okunmuş)
        var approved = await db.Appointments.AsNoTracking()
            .Where(a => a.StudentId == studentId && a.Status == AppointmentStatus.Approved && a.Date >= today)
            .OrderBy(a => a.Date).ThenBy(a => a.StartTime)
            .FirstOrDefaultAsync();
        if (approved is not null)
        {
            notifications.Add(New(NotificationTexts.AppointmentApproved(approved.Date, approved.StartTime, advisorName),
                studentId, studentId, null, approved.RespondedAt ?? approved.CreatedAt, read: true));
        }

        // Öğrenciye: düzeltme istenen belge (okunmuş)
        var correction = await db.Documents.AsNoTracking()
            .Where(d => d.StudentId == studentId && d.Status == DocumentStatus.CorrectionRequested)
            .OrderByDescending(d => d.ReviewedAt)
            .Select(d => new { d.Type, CategoryName = d.DocumentCategory == null ? null : d.DocumentCategory.Name, d.ReviewedAt, d.UploadedAt })
            .FirstOrDefaultAsync();
        if (correction is not null)
        {
            notifications.Add(New(NotificationTexts.DocumentCorrectionRequested(NotificationTexts.DocumentLabel(correction.Type, correction.CategoryName)),
                studentId, studentId, null, correction.ReviewedAt ?? correction.UploadedAt, read: true));
        }

        return notifications;
    }
}
