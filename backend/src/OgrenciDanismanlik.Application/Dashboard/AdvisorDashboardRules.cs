using System.Globalization;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Dashboard;

/// <summary>
/// Danışman panelinin saf kuralları (veritabanından bağımsız, birim testli).
/// </summary>
public static class AdvisorDashboardRules
{
    /// <summary>Panelde gösterilen en fazla satır sayısı (dikkat listesi ve planlanan görüşmeler).</summary>
    public const int ListLimit = 5;

    /// <summary>"Bekleyen talepler" kartında gösterilen en fazla talep (tasarımda 2 talep + "1 talep daha").</summary>
    public const int PendingLimit = 3;

    /// <summary>Rozet önceliği: GANO > devamsızlık > ders tekrarı > eksik zorunlu ders.</summary>
    private static readonly AlertType[] TypePriority =
        [AlertType.LowGpa, AlertType.AbsenceNearLimit, AlertType.CourseRepeat, AlertType.MissingMandatoryCourses];

    private static readonly StringComparer TurkishNames = StringComparer.Create(CultureInfo.GetCultureInfo("tr-TR"), ignoreCase: true);

    /// <summary>
    /// Uyarı gruplarının sırası; ilki satırın ana rozetidir.
    /// Önce görüşülmemiş uyarısı olan gruplar, sonra tür önceliği.
    /// </summary>
    public static IReadOnlyList<DashboardAlertGroup> OrderAlertGroups(IEnumerable<DashboardAlertGroup> groups) =>
        groups
            .OrderBy(g => g.UndiscussedCount > 0 ? 0 : 1)
            .ThenBy(g => Array.IndexOf(TypePriority, g.Type))
            .ToList();

    /// <summary>
    /// "Dikkat gerektiren öğrenciler" sırası:
    /// 1) görüşülmemiş açık uyarı sayısı çoktan aza (sayısı 0 olanlar, yani yalnızca görüşülmüş uyarısı veya
    /// yalnızca takip işareti olanlar, böylece sona kalır), 2) son görüşme eskiden yeniye ("görüşme yok" en başta), 3) soyad, ad.
    /// </summary>
    public static IReadOnlyList<DashboardStudent> OrderAttention(IEnumerable<DashboardStudent> students) =>
        students
            .OrderByDescending(Undiscussed)
            .ThenBy(s => s.LastMeetingDate ?? DateOnly.MinValue)
            .ThenBy(s => s.LastName, TurkishNames)
            .ThenBy(s => s.FirstName, TurkishNames)
            .ThenBy(s => s.StudentNumber, StringComparer.Ordinal)
            .ToList();

    /// <summary>Planlanan görüşme bugünden önceyse gecikmiştir (bugün olan gecikmiş sayılmaz).</summary>
    public static bool IsOverdue(DateOnly nextMeetingDate, DateOnly today) => nextMeetingDate < today;

    /// <summary>
    /// Planlanan görüşmeler tarih sırasıyla; böylece gecikmişler (geçmiş tarihler) en üstte, sonra yaklaşanlar.
    /// </summary>
    public static IReadOnlyList<PlannedMeeting> OrderPlanned(IEnumerable<PlannedMeeting> meetings) =>
        meetings
            .OrderBy(m => m.NextMeetingDate)
            .ThenBy(m => m.LastName, TurkishNames)
            .ThenBy(m => m.FirstName, TurkishNames)
            .ToList();

    private static int Undiscussed(DashboardStudent student) => student.Alerts.Sum(a => a.UndiscussedCount);
}
