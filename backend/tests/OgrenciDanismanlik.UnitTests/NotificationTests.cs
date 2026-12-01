using OgrenciDanismanlik.Application.Notifications;
using OgrenciDanismanlik.Domain.Enums;
using static OgrenciDanismanlik.Application.Notifications.NotificationTexts;

namespace OgrenciDanismanlik.UnitTests;

public class NotificationTextsTests
{
    private static readonly DateOnly Date = new(2026, 10, 28);
    private static readonly TimeOnly Time = new(14, 0);

    [Fact]
    public void Dates_are_written_in_turkish() => Assert.Equal("28 Eki 2026, 14:00", When(Date, Time));

    [Fact]
    public void Appointment_texts_and_links()
    {
        Assert.Equal(new NotificationText(NotificationType.AppointmentRequested, "Yeni randevu talebi",
            "Mehmet Yılmaz · 28 Eki 2026, 14:00 · Ders seçimi", "/randevular"),
            AppointmentRequested("Mehmet Yılmaz", Date, Time, MeetingTopic.CourseSelection));

        Assert.Equal(new NotificationText(NotificationType.AppointmentApproved, "Randevunuz onaylandı",
            "28 Eki 2026, 14:00 · Dr. Öğr. Üyesi Ayşe Kaya", "/randevularim"),
            AppointmentApproved(Date, Time, "Dr. Öğr. Üyesi Ayşe Kaya"));

        Assert.Equal("Randevu talebiniz reddedildi", AppointmentRejected(Date, Time).Title);
        Assert.Equal("28 Eki 2026, 14:00", AppointmentRejected(Date, Time).Body);
        Assert.Contains("Önerilen saat: 28 Eki 2026, 14:00", AppointmentProposed(Date, Time).Body);
        Assert.Equal("/randevular", AppointmentProposalAccepted("Mehmet Yılmaz", Date, Time).Link);
        Assert.Equal("/randevular", AppointmentCancelledByStudent("Mehmet Yılmaz", Date, Time).Link);
        Assert.Equal("/randevularim", AppointmentCancelledByAdvisor(Date, Time).Link);
        Assert.Equal(NotificationType.AppointmentCancelled, AppointmentCancelledByAdvisor(Date, Time).Type);
    }

    [Fact]
    public void Document_texts_use_type_not_file_name()
    {
        Assert.Equal(new NotificationText(NotificationType.DocumentUploaded, "Yeni belge", "Mehmet Yılmaz · Staj belgesi", "/belgeler"),
            DocumentUploaded("Mehmet Yılmaz", DocumentType.Internship, isCorrectedVersion: false));
        Assert.Equal("Düzeltilmiş belge gönderildi", DocumentUploaded("Mehmet Yılmaz", DocumentType.Petition, true).Title);
        Assert.Equal(new NotificationText(NotificationType.DocumentCorrectionRequested, "Belgeniz için düzeltme istendi",
            "Ders muafiyet talebi", "/belgelerim"), DocumentCorrectionRequested(DocumentType.CourseExemption));
        Assert.Equal("Belgeniz incelendi", DocumentReviewed(DocumentType.Other).Title);
    }

    [Fact]
    public void Assignment_texts()
    {
        Assert.Equal("Yeni danışmanınız: Doç. Dr. Ali Demir", AdvisorChanged("Doç. Dr. Ali Demir", 0).Body);
        Assert.Equal("Yeni danışmanınız: Doç. Dr. Ali Demir · Önceki danışmanınızla olan 2 randevunuz iptal edildi",
            AdvisorChanged("Doç. Dr. Ali Demir", 2).Body);
        Assert.Equal("Yeni öğrenci atandı", StudentsAssigned(1).Title);
        Assert.Equal("Yeni öğrenciler atandı", StudentsAssigned(3).Title);
        Assert.Equal("3 öğrenci danışmanlığınıza atandı", StudentsAssigned(3).Body);
    }

    [Fact]
    public void Alert_summary_lists_types_in_fixed_order()
    {
        var text = AlertsSummary(4, [AlertType.LowGpa]);
        Assert.Equal("4 öğrencide yeni uyarı: GANO", text.Body);
        Assert.Equal("/ogrencilerim?durum=dikkat", text.Link);
    }
}

public class NotificationRulesTests
{
    [Fact]
    public void Group_key_contains_the_day() =>
        Assert.Equal("alerts:2026-11-21", NotificationRules.GroupKey(NotificationRules.AlertsGroup, new DateOnly(2026, 11, 21)));

    [Fact]
    public void Merge_unions_students_and_types_without_double_counting()
    {
        var first = NotificationRules.Merge(null, [3, 1, 3], [AlertType.LowGpa]);
        Assert.Equal([1, 3], first.StudentIds);

        var merged = NotificationRules.Merge(first, [3, 7], [AlertType.LowGpa, AlertType.LowGpa]);
        Assert.Equal([1, 3, 7], merged.StudentIds);   // öğrenci 3'ün ikinci uyarısı sayıyı artırmaz
        Assert.Equal([AlertType.LowGpa], merged.AlertTypes);
    }

    [Fact]
    public void Payload_round_trips_and_bad_json_is_ignored()
    {
        var payload = NotificationRules.Merge(null, [5, 2], [AlertType.LowGpa]);
        var json = NotificationRules.Serialize(payload);

        var back = NotificationRules.Deserialize(json)!;
        Assert.Equal(payload.StudentIds, back.StudentIds);
        Assert.Equal(payload.AlertTypes, back.AlertTypes);
        Assert.Contains("LowGpa", json);
        Assert.Null(NotificationRules.Deserialize("{bozuk"));
        Assert.Null(NotificationRules.Deserialize(null));
    }

    [Fact]
    public void Payload_with_removed_alert_type_is_ignored_and_summary_starts_over()
    {
        // 5.9'da kaldırılan türler eski özetlerde metin olarak durabilir; okunamayan özet yok sayılır (hata vermez)
        Assert.Null(NotificationRules.Deserialize("""{"studentIds":[1,2],"alertTypes":["LowGpa","CourseRepeat"]}"""));

        var merged = NotificationRules.Merge(NotificationRules.Deserialize("""{"studentIds":[1],"alertTypes":["AbsenceNearLimit"]}"""),
            [4], [AlertType.LowGpa]);
        Assert.Equal([4], merged.StudentIds);
        Assert.Equal([AlertType.LowGpa], merged.AlertTypes);
    }

    [Fact]
    public void Very_large_payload_stays_within_column_limit()
    {
        var payload = NotificationRules.Merge(null, Enumerable.Range(100000, 600), []);
        Assert.True(NotificationRules.Serialize(payload).Length <= NotificationRules.PayloadMaxLength);
    }
}
