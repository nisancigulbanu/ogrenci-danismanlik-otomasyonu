using System.Globalization;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Notifications;

/// <summary>Bildirimin metni ve bağlantısı.</summary>
public sealed record NotificationText(NotificationType Type, string Title, string Body, string Link);

/// <summary>
/// Bildirim metinleri (saf, birim testli). Yalnızca olayı anlatır: kim, ne zaman, hangi tür.
/// Danışmanın veya öğrencinin yazdığı serbest açıklamalar (ret/iptal gerekçesi, öneri ve düzeltme notu, randevu ve belge
/// açıklaması) ve dosya adları bilinçli olarak parametre bile değildir; bildirimler tablosuna kopyalanmazlar.
/// Açıklamanın kendisi bağlantıdaki sayfada görünür.
/// </summary>
public static class NotificationTexts
{
    public const string StudentAppointmentsLink = "/randevularim";
    public const string AdvisorAppointmentsLink = "/randevular";
    public const string StudentDocumentsLink = "/belgelerim";
    public const string AdvisorDocumentsLink = "/belgeler";
    public const string AdvisorStudentsLink = "/ogrencilerim";
    public const string AttentionLink = "/ogrencilerim?durum=dikkat";
    public const string SyncLink = "/senkronizasyon";

    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>"28 Eki 2026, 14:00"</summary>
    public static string When(DateOnly date, TimeOnly time) =>
        $"{date.ToString("d MMM yyyy", Turkish)}, {time.ToString("HH\\:mm", Turkish)}";

    // --- Randevu ---

    public static NotificationText AppointmentRequested(string studentName, DateOnly date, TimeOnly time, MeetingTopic topic) =>
        new(NotificationType.AppointmentRequested, "Yeni randevu talebi",
            $"{studentName} · {When(date, time)} · {TopicLabel(topic)}", AdvisorAppointmentsLink);

    public static NotificationText AppointmentApproved(DateOnly date, TimeOnly time, string advisorName) =>
        new(NotificationType.AppointmentApproved, "Randevunuz onaylandı", $"{When(date, time)} · {advisorName}", StudentAppointmentsLink);

    public static NotificationText AppointmentRejected(DateOnly date, TimeOnly time) =>
        new(NotificationType.AppointmentRejected, "Randevu talebiniz reddedildi", When(date, time), StudentAppointmentsLink);

    public static NotificationText AppointmentProposed(DateOnly proposedDate, TimeOnly proposedTime) =>
        new(NotificationType.AppointmentProposed, "Danışmanınız başka bir saat önerdi",
            $"Önerilen saat: {When(proposedDate, proposedTime)} · onayınızı bekliyor", StudentAppointmentsLink);

    public static NotificationText AppointmentProposalAccepted(string studentName, DateOnly date, TimeOnly time) =>
        new(NotificationType.AppointmentProposalAccepted, "Önerdiğiniz saat kabul edildi",
            $"{studentName} · {When(date, time)}", AdvisorAppointmentsLink);

    /// <summary>Öğrenci randevuyu veya talebini iptal etti (danışmana).</summary>
    public static NotificationText AppointmentCancelledByStudent(string studentName, DateOnly date, TimeOnly time) =>
        new(NotificationType.AppointmentCancelled, "Randevu iptal edildi", $"{studentName} · {When(date, time)}", AdvisorAppointmentsLink);

    /// <summary>Danışman onaylı randevuyu iptal etti (öğrenciye).</summary>
    public static NotificationText AppointmentCancelledByAdvisor(DateOnly date, TimeOnly time) =>
        new(NotificationType.AppointmentCancelled, "Randevunuz iptal edildi", When(date, time), StudentAppointmentsLink);

    // --- Belge ---

    public static NotificationText DocumentUploaded(string studentName, string documentLabel, bool isCorrectedVersion) =>
        new(NotificationType.DocumentUploaded, isCorrectedVersion ? "Düzeltilmiş belge gönderildi" : "Yeni belge",
            $"{studentName} · {documentLabel}", AdvisorDocumentsLink);

    public static NotificationText DocumentReviewed(string documentLabel) =>
        new(NotificationType.DocumentReviewed, "Belgeniz incelendi", documentLabel, StudentDocumentsLink);

    public static NotificationText DocumentCorrectionRequested(string documentLabel) =>
        new(NotificationType.DocumentCorrectionRequested, "Belgeniz için düzeltme istendi", documentLabel, StudentDocumentsLink);

    /// <summary>
    /// Danışman belge kategorisi açtı (8.6): "Danışmanınız "Staj defteri" belgesini istiyor · Son gün: 30 Eyl 2027".
    /// Açılış ileri bir gündeyse "1 Haz 2027'de açılacak" da yazar.
    /// </summary>
    public static NotificationText DocumentRequested(string categoryName, DateOnly opensOn, DateOnly closesOn, DateOnly today) =>
        new(NotificationType.DocumentRequested, $"Danışmanınız \"{categoryName}\" belgesini istiyor",
            (opensOn > today ? $"Yükleme {Day(opensOn)} tarihinde açılacak · " : "") + $"Son gün: {Day(closesOn)}",
            StudentDocumentsLink);

    /// <summary>"30 Eyl 2027"</summary>
    public static string Day(DateOnly date) => date.ToString("d MMM yyyy", Turkish);

    /// <summary>Belgenin bildirimde ve listelerde görünen adı: kategoriye yüklendiyse kategorinin adı, değilse türü.</summary>
    public static string DocumentLabel(DocumentType type, string? categoryName) =>
        type == DocumentType.Category && categoryName is not null ? categoryName : DocumentTypeLabel(type);

    // --- Danışman ataması ---

    public static NotificationText AdvisorChanged(string newAdvisorName, int cancelledAppointments) =>
        new(NotificationType.AdvisorChanged, "Danışmanınız değişti",
            $"Yeni danışmanınız: {newAdvisorName}"
            + (cancelledAppointments > 0 ? $" · Önceki danışmanınızla olan {cancelledAppointments} randevunuz iptal edildi" : ""),
            StudentAppointmentsLink);

    public static NotificationText StudentsAssigned(int studentCount) =>
        new(NotificationType.StudentsAssigned, studentCount == 1 ? "Yeni öğrenci atandı" : "Yeni öğrenciler atandı",
            $"{studentCount} öğrenci danışmanlığınıza atandı", AdvisorStudentsLink);

    // --- Uyarılar ---

    public static NotificationText AlertsSummary(int studentCount, IReadOnlyCollection<AlertType> types) =>
        new(NotificationType.AlertsSummary, "Yeni uyarılar",
            $"{studentCount} öğrencide yeni uyarı: {string.Join(", ", types.Order().Select(AlertWord))}", AttentionLink);

    // --- Senkronizasyon (sistem yöneticisi) ---

    /// <summary>
    /// OBİS senkronizasyonu başarısız. Hata mesajı bilinçli olarak parametre değildir (bağlantı ayrıntısı içerebilir);
    /// ayrıntı yalnızca senkronizasyon ekranında görünür.
    /// </summary>
    public static NotificationText SyncFailed(DateTime localStartedAt, int consecutiveFailures)
    {
        var when = When(DateOnly.FromDateTime(localStartedAt), TimeOnly.FromDateTime(localStartedAt));
        var body = consecutiveFailures > 1
            ? $"{consecutiveFailures} çalışma üst üste başarısız · son: {when} · mevcut veri korundu"
            : $"Mevcut veri korundu · {when}";
        return new(NotificationType.SyncFailed, "OBİS senkronizasyonu başarısız", body, SyncLink);
    }

    private static string TopicLabel(MeetingTopic topic) => topic switch
    {
        MeetingTopic.AcademicStatus => "Akademik durum",
        MeetingTopic.CourseSelection => "Ders seçimi",
        MeetingTopic.Internship => "Staj",
        MeetingTopic.Career => "Kariyer",
        MeetingTopic.Personal => "Kişisel / motivasyon",
        _ => "Diğer"
    };

    public static string DocumentTypeLabel(DocumentType type) => type switch
    {
        DocumentType.Internship => "Staj belgesi",
        DocumentType.Petition => "Dilekçe",
        DocumentType.CourseExemption => "Ders muafiyet talebi",
        DocumentType.Category => "Belge",
        _ => "Diğer"
    };

    private static string AlertWord(AlertType type) => type switch
    {
        AlertType.LowGpa => "GANO",
        _ => type.ToString()
    };
}
