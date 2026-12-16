using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Students;
using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;
using OgrenciDanismanlik.Infrastructure.Persistence;

namespace OgrenciDanismanlik.Infrastructure.Identity;

/// <summary>
/// YALNIZCA GELİŞTİRME İÇİN: demo danışmanın (ayse.kaya) birkaç öğrencisine sahte görüşme notları ekler.
/// Not tablosu boşsa çalışır; tarihler bugüne göre hesaplanır ki demo her zaman güncel görünsün.
/// </summary>
internal static class DemoMeetingNoteSeeder
{
    private const string DemoAdvisorEmailPrefix = "akaya@";
    private const string LegacyDemoAdvisorEmailPrefix = "ayse.kaya@";
    private const string DemoStudentNumber = "220201034";

    public static async Task<int> SeedAsync(AppDbContext db, IAppClock clock)
    {
        if (await db.MeetingNotes.AnyAsync())
        {
            return 0;
        }

        var advisor = await db.Advisors.FirstOrDefaultAsync(a =>
            a.Email.StartsWith(DemoAdvisorEmailPrefix) || a.Email.StartsWith(LegacyDemoAdvisorEmailPrefix));
        if (advisor is null)
        {
            return 0;
        }

        // Danışmanın aktif öğrencilerinden: önce Mehmet Yılmaz, sonra listedeki ilk iki öğrenci
        var studentIds = await db.AdvisorAssignments
            .Where(a => a.AdvisorId == advisor.Id && a.EndDate == null && a.Student.IsActive)
            .OrderBy(a => a.Student.StudentNumber == DemoStudentNumber ? 0 : 1).ThenBy(a => a.Student.StudentNumber)
            .Select(a => a.StudentId)
            .Take(3)
            .ToListAsync();
        if (studentIds.Count == 0)
        {
            return 0;
        }

        var now = clock.UtcNow;
        var today = clock.Today;

        MeetingNote Note(int studentId, int daysAgo, MeetingType type, MeetingTopic topic, string summary,
            string? decision = null, string? nextStep = null, bool shared = false, int? followUpInDays = null,
            string? followUpReason = null, string? topicTitle = null) => new()
        {
            StudentId = studentId,
            AdvisorId = advisor.Id,
            AuthorTitle = advisor.Title,
            AuthorFullName = $"{advisor.FirstName} {advisor.LastName}",
            MeetingDate = today.AddDays(-daysAgo),
            MeetingType = type,
            Topic = topic,
            TopicTitle = topic == MeetingTopic.Other ? topicTitle : null,
            Summary = summary,
            Decision = decision,
            NextStep = nextStep,
            IsSharedWithStudent = shared,
            RequiresFollowUp = followUpInDays is not null,
            FollowUpReason = followUpInDays is not null ? followUpReason : null,
            NextMeetingDate = followUpInDays is { } days ? today.AddDays(days) : null,
            CreatedAt = now.AddDays(-daysAgo)
        };

        var first = studentIds[0];
        var notes = new List<MeetingNote>
        {
            Note(first, 35, MeetingType.InPerson, MeetingTopic.AcademicStatus,
                "GANO'nun 2.00 altına düştüğü konuşuldu. Bu dönem Veritabanı ve İşletim Sistemleri derslerine odaklanma kararı alındı.",
                decision: "Haftalık çalışma planı hazırlanacak.",
                nextStep: "Çalışma planını bir sonraki görüşmeye getirecek.",
                shared: true, followUpInDays: 10,
                followUpReason: "GANO 2.00 altında; çalışma planına uyup uymadığı izlenecek."),
            Note(first, 56, MeetingType.Online, MeetingTopic.CourseSelection,
                "Üst dönemden ders alma isteği konuşuldu. Önce tekrar edilen Veritabanı dersinin tamamlanması önerildi.",
                decision: "Ders kaydı buna göre onaylandı.", shared: true),
            Note(first, 250, MeetingType.InPerson, MeetingTopic.Internship,
                "Yaz stajı için kurum araştırması yapıyor. Staj başvuru evraklarının süreci anlatıldı."),
            Note(first, 15, MeetingType.Online, MeetingTopic.Other,
                "Çift anadal başvuru koşulları ve GANO şartı değerlendirildi.",
                shared: true,
                topicTitle: "Çift anadal başvuru süreci")
        };
        if (studentIds.Count > 1)
        {
            notes.Add(Note(studentIds[1], 20, MeetingType.Phone, MeetingTopic.Career,
                "Yüksek lisans ve sektör seçenekleri konuşuldu.", nextStep: "İlgilendiği alanlarda kısa bir liste hazırlayacak.", shared: true));
        }
        if (studentIds.Count > 2)
        {
            notes.Add(Note(studentIds[2], 12, MeetingType.InPerson, MeetingTopic.Personal,
                "Dönem başındaki uyum sorunları konuşuldu; üniversitenin psikolojik danışmanlık birimi hakkında bilgi verildi.",
                followUpInDays: 14,
                followUpReason: "Uyum sorunları; psikolojik danışmanlık birimine gidip gitmediği sorulacak."));
        }

        // Arşiv (Salı revizyonu, madde 2): danışmanın mezun olmuş eski öğrencisinde geçmiş görüşmeler
        var formerId = await db.AdvisorAssignments
            .Where(a => a.AdvisorId == advisor.Id && a.EndDate != null)
            .Select(a => a.Student)
            .Where(StudentArchiveRules.IsArchived)
            .OrderBy(s => s.Status == StudentStatus.Graduated ? 0 : 1).ThenBy(s => s.StudentNumber)
            .Select(s => (int?)s.Id)
            .FirstOrDefaultAsync();
        if (formerId is { } former)
        {
            notes.Add(Note(former, 200, MeetingType.InPerson, MeetingTopic.Career,
                "Mezuniyet sonrası planlar konuşuldu: yazılım sektöründe iş başvurusu ve yüksek lisans seçenekleri karşılaştırıldı.",
                decision: "Önce sektörde deneyim kazanmayı tercih etti.", shared: true));
            notes.Add(Note(former, 260, MeetingType.Online, MeetingTopic.CourseSelection,
                "Son dönem ders yükü ve bitirme projesi danışmanı seçimi değerlendirildi.",
                nextStep: "Bitirme projesi konusunu belirleyip bildirecek."));
        }

        db.MeetingNotes.AddRange(notes);
        await db.SaveChangesAsync();
        return notes.Count;
    }
}
