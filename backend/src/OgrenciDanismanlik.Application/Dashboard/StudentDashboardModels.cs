using OgrenciDanismanlik.Application.Appointments;
using OgrenciDanismanlik.Application.MeetingNotes;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Dashboard;

/// <summary>
/// Bu dönemki bir ders. AbsenceNearLimit: devamsızlık sınırına bir hafta (veya daha az) kaldı; öğrencinin derse gitmesi
/// için bilmesi gereken bilgi olduğundan gösterilir. GANO eşiği ise öğrenciye hiç dönmez (K-34).
/// </summary>
public sealed record StudentCourseSummary(
    string Code,
    string Name,
    int Ects,
    bool IsRepeat,
    int? AbsenceCount,
    int? AbsenceLimit,
    bool AbsenceNearLimit);

/// <summary>
/// Akademik özet (OBİS verisi + müfredat karşılaştırması). Eşik, uyarı ve "Dikkat" bilgisi içermez.
/// MissingMandatoryCount: geçilmemiş zorunlu derslerin tamamı (sonraki yarıyıllar dahil, K-41);
/// OverdueMandatoryCount: bunlardan planlandığı yarıyıl geride kalmış olanlar.
/// </summary>
public sealed record StudentAcademicSummary(
    int ClassYear,
    decimal? Gpa,
    decimal? LastTermGpa,
    int TotalEcts,
    int GraduationEcts,
    string? CurrentTermLabel,
    int CurrentTermEcts,
    IReadOnlyList<StudentCourseSummary> CurrentCourses,
    bool HasCurriculum,
    int MandatoryCount,
    int MandatoryPassed,
    int MissingMandatoryCount,
    int OverdueMandatoryCount,
    DateTime? ObisLastSyncedAt);

/// <summary>Ana sayfadaki randevu satırı (yaklaşan randevu veya yanıt bekleyen saat önerisi).</summary>
public sealed record StudentDashboardAppointment(
    int Id,
    DateOnly Date,
    TimeOnly StartTime,
    MeetingType MeetingType,
    MeetingTopic Topic);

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
