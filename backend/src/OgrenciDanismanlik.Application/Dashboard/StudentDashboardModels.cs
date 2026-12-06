using OgrenciDanismanlik.Application.Appointments;
using OgrenciDanismanlik.Application.MeetingNotes;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Dashboard;

/// <summary>
/// Akademik özet (OBİS verisi). Eşik, uyarı ve "Dikkat" bilgisi içermez (K-34). Ders ve not listesi kapsam dışıdır (5.9):
/// CurrentTermEcts OBİS'ten toplam olarak gelir; GraduationEcts bölüm ayarıdır.
/// </summary>
public sealed record StudentAcademicSummary(
    int ClassYear,
    decimal? Gpa,
    decimal? LastTermGpa,
    int TotalEcts,
    int GraduationEcts,
    string? CurrentTermLabel,
    int CurrentTermEcts,
    DateTime? ObisLastSyncedAt);

/// <summary>Ana sayfadaki randevu satırı (yaklaşan randevu veya yanıt bekleyen saat önerisi).</summary>
public sealed record StudentDashboardAppointment(
    int Id,
    DateOnly Date,
    TimeOnly StartTime,
    MeetingType MeetingType,
    MeetingTopic Topic,
    string? TopicTitle);

/// <summary>
/// Öğrenci ana sayfası (rapor Bölüm 4 ve 12: danışman bilgisi, yaklaşan randevu, akademik özet).
/// Advisor: aktif danışman; atanmamışsa boş. NextAppointment: başlamamış onaylı randevuların en yakını (UpcomingCount toplamı).
/// Proposals: danışmanın önerdiği, öğrencinin yanıtını bekleyen ve saati geçmemiş randevular (ProposedCount toplamı).
/// PendingRequestCount: danışmanın yanıtını bekleyen, saati geçmemiş talepler.
/// DocumentCorrectionCount: düzeltme istenen ve henüz düzeltilmiş sürümü gönderilmemiş belgeler.
/// SharedNotes: kendisiyle paylaşılan en yeni notlar (SharedNoteCount toplamı).
/// Uyarılar, GANO eşiği, takip işaretleri ve paylaşılmamış notlar bu tipte yer almaz (K-20, K-34).
/// </summary>
public sealed record StudentDashboard(
    DateOnly Today,
    string FirstName,
    AppointmentAdvisorInfo? Advisor,
    StudentAcademicSummary Academic,
    StudentDashboardAppointment? NextAppointment,
    int UpcomingCount,
    IReadOnlyList<StudentDashboardAppointment> Proposals,
    int ProposedCount,
    int PendingRequestCount,
    int DocumentCorrectionCount,
    int DocumentPendingCount,
    IReadOnlyList<SharedNoteSummary> SharedNotes,
    int SharedNoteCount);
