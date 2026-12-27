using System.Globalization;
using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Students;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;
using OgrenciDanismanlik.Infrastructure.Persistence;

namespace OgrenciDanismanlik.Infrastructure.Identity;

/// <summary>
/// YALNIZCA GELİŞTİRME İÇİN: danışmanların öğrencilerine kurgusal görüşme notları ekler. Metin öğrencinin OBİS'ten gelen
/// durumuna göre seçilir (sınıf, GANO, Erasmus, ayrılmış): GANO notu yalnızca eşiğin altındaki öğrenciye yazılır, öyle bir
/// öğrenci yoksa hiç yazılmaz. Not tablosu boşsa çalışır; tarihler bugüne göredir.
/// </summary>
internal static class DemoMeetingNoteSeeder
{
    /// <summary>Örnek görüşme: hangi öğrenciye uyar, ne konuşuldu.</summary>
    private sealed record Scenario(
        Func<DemoStudent, bool> Fits, int DaysAgo, MeetingType Type, MeetingTopic Topic, string Summary,
        string? Decision = null, string? NextStep = null, bool Shared = false, int? FollowUpInDays = null,
        string? FollowUpReason = null, string? TopicTitle = null);

    public static async Task<int> SeedAsync(AppDbContext db, IAppClock clock, IReadOnlyList<DemoAdvisor> advisors)
    {
        if (await db.MeetingNotes.AnyAsync())
        {
            return 0;
        }

        var notes = new List<MeetingNote>();
        foreach (var advisor in advisors)
        {
            // Listedeki ilk öğrencinin (hızlı giriş hesabı) geçmişi dolu olsun
            var first = advisor.Students.FirstOrDefault(s => s.IsStudying);
            if (first is not null)
            {
                notes.AddRange(History(advisor.GpaThreshold).Where(s => s.Fits(first)).Select(s => Note(advisor.Advisor, first.Id, s, clock)));
            }

            // Diğerlerinde her senaryo, durumu uyan başka bir öğrenciye yazılır
            var picker = new DemoStudentPicker(advisor.Students.Where(s => s != first));
            foreach (var scenario in Others(advisor.GpaThreshold))
            {
                if (picker.Next(scenario.Fits) is { } student)
                {
                    notes.Add(Note(advisor.Advisor, student.Id, scenario, clock));
                }
            }

            notes.AddRange(await ArchiveNotesAsync(db, advisor.Advisor, clock));
        }

        db.MeetingNotes.AddRange(notes);
        await db.SaveChangesAsync();
        return notes.Count;
    }

    private static IEnumerable<Scenario> History(decimal threshold) =>
    [
        LowGpa(threshold, daysAgo: 24),
        new(s => s.ClassYear >= 4, 18, MeetingType.InPerson, MeetingTopic.AcademicStatus,
            "Bitirme projesinin konusu ve takvimi konuşuldu. Konuyu daraltması ve ilk çalışan sürümü dönem bitmeden göstermesi önerildi.",
            Decision: "Proje kapsamı üç ana ekranla sınırlandı.",
            NextStep: "Bir sayfalık proje planını ve iş takvimini getirecek.",
            Shared: true, FollowUpInDays: 10, FollowUpReason: "Bitirme projesi takvimi sıkışık; plana uyup uymadığı izlenecek."),
        new(s => s.ClassYear is 2 or 3, 18, MeetingType.InPerson, MeetingTopic.AcademicStatus,
            "Dönem içi ders yükü ve sınav hazırlığı konuşuldu. Programlama derslerine haftalık düzenli çalışma saati ayırması önerildi.",
            Decision: "Haftalık çalışma planı hazırlanacak.",
            NextStep: "Çalışma planını bir sonraki görüşmeye getirecek.",
            Shared: true, FollowUpInDays: 10, FollowUpReason: "Çalışma planına uyup uymadığı izlenecek."),
        new(s => s.ClassYear <= 1, 18, MeetingType.InPerson, MeetingTopic.AcademicStatus,
            "Üniversiteye uyum ve ilk dönem dersleri konuşuldu. Ders kaydı, devam zorunluluğu ve sınav sistemi anlatıldı.",
            NextStep: "Zorlandığı dersleri not edip bir sonraki görüşmeye getirecek.",
            Shared: true, FollowUpInDays: 10, FollowUpReason: "İlk dönem; derslere uyumu izlenecek."),
        new(s => s.ClassYear >= 4, 32, MeetingType.Online, MeetingTopic.Other,
            "Mezuniyet için kalan dersler ve toplam AKTS birlikte kontrol edildi. Eksik seçmeli ders için bahar dönemi önerildi.",
            Shared: true, TopicTitle: "Mezuniyet şartlarının kontrolü"),
        new(s => s.ClassYear is 2 or 3, 32, MeetingType.Online, MeetingTopic.Other,
            "Çift anadal ve yandal programlarının başvuru koşulları anlatıldı. Kararını dönem sonu ortalamasına göre verecek.",
            Shared: true, TopicTitle: "Çift anadal başvuru süreci"),
        new(s => s.ClassYear >= 3, 160, MeetingType.InPerson, MeetingTopic.Internship,
            "Yaz stajı için kurum araştırması yapıyor. Staj başvuru evrakları ve son teslim tarihleri anlatıldı.",
            NextStep: "Kabul yazısını sisteme yükleyecek."),
        new(s => s.ClassYear >= 2, 88, MeetingType.Online, MeetingTopic.CourseSelection,
            "Güz dönemi seçmeli dersleri değerlendirildi. İlgi alanına uygun olarak veri tabanı ve web programlama dersleri önerildi.",
            Decision: "Ders kaydı buna göre onaylandı.", Shared: true)
    ];

    private static IEnumerable<Scenario> Others(decimal threshold) =>
    [
        LowGpa(threshold, daysAgo: 21),
        new(s => s.IsStudying && s.IsLowGpa, 12, MeetingType.Online, MeetingTopic.CourseSelection,
            "Ortalamasını yükseltmek için tekrar edeceği dersler belirlendi. Yeni ders yükünü azaltması önerildi.",
            Decision: "Önce düşük notlu iki dersi tekrar edecek.", Shared: true,
            FollowUpInDays: 20, FollowUpReason: "Tekrar ettiği derslerin ara sınav sonuçlarına bakılacak."),
        new(s => s.Status is StudentStatus.Erasmus or StudentStatus.Farabi or StudentStatus.Mevlana, 30, MeetingType.Online, MeetingTopic.CourseSelection,
            "Değişim programında aldığı dersler ve dönüşte yapılacak ders eşdeğerliği konuşuldu.",
            NextStep: "Karşı kurumdan alacağı not dökümünü dönüşte getirecek.", Shared: true),
        new(s => s.IsStudying && s.ClassYear >= 4, 20, MeetingType.Phone, MeetingTopic.Career,
            "Mezuniyet sonrası için yüksek lisans ve sektör seçenekleri karşılaştırıldı.",
            NextStep: "İlgilendiği alanlarda kısa bir liste hazırlayacak.", Shared: true),
        new(s => s.IsStudying && s.ClassYear <= 1, 13, MeetingType.InPerson, MeetingTopic.Personal,
            "Yeni şehre ve üniversiteye uyum konuşuldu; üniversitenin psikolojik danışmanlık birimi hakkında bilgi verildi.",
            FollowUpInDays: 14, FollowUpReason: "Uyum süreci; destek almak isteyip istemediği sorulacak."),
        new(s => s.IsStudying && s.ClassYear >= 3, 7, MeetingType.InPerson, MeetingTopic.Internship,
            "Staj yapmak istediği alanlar konuşuldu. Özgeçmişindeki proje bölümünü ayrıntılandırması önerildi.",
            NextStep: "Güncel özgeçmişini gönderecek.", Shared: true),
        new(s => s.IsStudying && s.ClassYear >= 2, 34, MeetingType.Online, MeetingTopic.CourseSelection,
            "Seçmeli ders tercihleri ve ders çakışmaları gözden geçirildi.", Decision: "Çakışan ders bahar dönemine bırakıldı."),
        new(s => s.Status == StudentStatus.Frozen, 40, MeetingType.Phone, MeetingTopic.Other,
            "Kaydını dondurduğu dönem ve dönüşte izleyeceği adımlar konuşuldu.",
            FollowUpInDays: 30, FollowUpReason: "Kayıt dondurma bitmeden dönüş planı sorulacak.", TopicTitle: "Kayıt dondurma")
    ];

    private static Scenario LowGpa(decimal threshold, int daysAgo)
    {
        var limit = threshold.ToString("0.00", CultureInfo.InvariantCulture);
        return new(s => s.IsStudying && s.IsLowGpa, daysAgo, MeetingType.InPerson, MeetingTopic.AcademicStatus,
            $"GANO'sunun {limit} sınırının altında olduğu konuşuldu. Zorlandığı dersler belirlendi ve haftalık çalışma düzeni planlandı.",
            Decision: "Haftalık çalışma planı hazırlanacak.",
            NextStep: "Çalışma planını bir sonraki görüşmeye getirecek.",
            Shared: true, FollowUpInDays: 10, FollowUpReason: $"GANO {limit} altında; çalışma planına uyup uymadığı izlenecek.");
    }

    /// <summary>Arşiv (Salı revizyonu, madde 2): danışmanın mezun olmuş ya da ayrılmış eski öğrencisinde geçmiş görüşmeler.</summary>
    private static async Task<IEnumerable<MeetingNote>> ArchiveNotesAsync(AppDbContext db, Advisor advisor, IAppClock clock)
    {
        var former = await db.AdvisorAssignments
            .Where(a => a.AdvisorId == advisor.Id && a.EndDate != null)
            .Select(a => a.Student)
            .Where(StudentArchiveRules.IsArchived)
            .OrderBy(s => s.Status == StudentStatus.Graduated ? 0 : 1).ThenByDescending(s => s.ClassYear).ThenBy(s => s.StudentNumber)
            .Select(s => new { s.Id, s.Status })
            .FirstOrDefaultAsync();
        if (former is null)
        {
            return [];
        }

        Scenario[] scenarios = former.Status == StudentStatus.Graduated
            ?
            [
                new(_ => true, 200, MeetingType.InPerson, MeetingTopic.Career,
                    "Mezuniyet sonrası planlar konuşuldu: yazılım sektöründe iş başvurusu ve yüksek lisans seçenekleri karşılaştırıldı.",
                    Decision: "Önce sektörde deneyim kazanmayı tercih etti.", Shared: true),
                new(_ => true, 260, MeetingType.Online, MeetingTopic.CourseSelection,
                    "Son dönem ders yükü ve bitirme projesi danışmanı seçimi değerlendirildi.",
                    NextStep: "Bitirme projesi konusunu belirleyip bildirecek.")
            ]
            :
            [
                new(_ => true, 200, MeetingType.InPerson, MeetingTopic.Other,
                    "Bölümden ayrılma düşüncesi konuşuldu. Kayıt dondurma ve yatay geçiş seçenekleri anlatıldı, öğrenci işlerine yönlendirildi.",
                    Decision: "Kararını ailesiyle görüştükten sonra verecek.", Shared: true, TopicTitle: "Bölümden ayrılma"),
                new(_ => true, 260, MeetingType.Online, MeetingTopic.AcademicStatus,
                    "Derslere devam konusunda yaşadığı sorunlar ve devamsızlık sınırı konuşuldu.",
                    NextStep: "Devam durumunu dersin sorumlularıyla görüşecek.")
            ];
        return scenarios.Select(s => Note(advisor, former.Id, s, clock));
    }

    private static MeetingNote Note(Advisor advisor, int studentId, Scenario s, IAppClock clock)
    {
        var date = DemoPeople.PreviousWorkDay(clock.Today.AddDays(-s.DaysAgo));
        return new MeetingNote
        {
            StudentId = studentId,
            AdvisorId = advisor.Id,
            AuthorTitle = advisor.Title,
            AuthorFullName = $"{advisor.FirstName} {advisor.LastName}",
            MeetingDate = date,
            MeetingType = s.Type,
            Topic = s.Topic,
            TopicTitle = s.TopicTitle,
            Summary = s.Summary,
            Decision = s.Decision,
            NextStep = s.NextStep,
            IsSharedWithStudent = s.Shared,
            RequiresFollowUp = s.FollowUpInDays is not null,
            FollowUpReason = s.FollowUpReason,
            NextMeetingDate = s.FollowUpInDays is { } days ? DemoPeople.NextWorkDay(clock.Today.AddDays(days)) : null,
            CreatedAt = clock.UtcNow.AddDays(date.DayNumber - clock.Today.DayNumber)
        };
    }
}
