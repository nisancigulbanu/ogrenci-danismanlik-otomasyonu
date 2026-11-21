using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Appointments;

/// <summary>
/// Randevu sorgularında tekrar eden, veritabanına çevrilebilen koşullar (tarih + saat ayrı sütunlarda durur).
/// "now" uygulamanın saat dilimindeki duvar saatidir (IAppClock.LocalNow).
/// </summary>
public static class AppointmentQueries
{
    /// <summary>Randevu henüz başlamadı.</summary>
    public static Expression<Func<Appointment, bool>> NotStarted(DateTime now)
    {
        var date = DateOnly.FromDateTime(now);
        var time = TimeOnly.FromDateTime(now);
        return a => a.Date > date || (a.Date == date && a.StartTime > time);
    }

    /// <summary>Randevu başladı (saati geldi veya geçti).</summary>
    public static Expression<Func<Appointment, bool>> Started(DateTime now)
    {
        var date = DateOnly.FromDateTime(now);
        var time = TimeOnly.FromDateTime(now);
        return a => a.Date < date || (a.Date == date && a.StartTime <= time);
    }

    /// <summary>Dilimi tutan durumlar (AppointmentRules.SlotHoldingStatuses; veritabanı index filtresiyle aynı).</summary>
    public static Expression<Func<Appointment, bool>> HoldsSlot() =>
        a => a.Status == AppointmentStatus.Pending || a.Status == AppointmentStatus.Proposed || a.Status == AppointmentStatus.Approved;

    /// <summary>Açık talep: danışmanın veya öğrencinin yanıtını bekliyor (AppointmentRules.OpenStatuses).</summary>
    public static Expression<Func<Appointment, bool>> IsOpen() =>
        a => a.Status == AppointmentStatus.Pending || a.Status == AppointmentStatus.Proposed;

    /// <summary>
    /// Danışman değişince (veya öğrencinin aktif ataması kapanınca) öğrencinin eski danışmanla olan, başlamamış açık talepleri
    /// ve onaylı randevuları iptal edilir; böylece öğrenci yeni danışmanından randevu alabilir ve eski danışmanın takviminde
    /// erişemeyeceği bir randevu kalmaz. Değişiklikler izlenir, kaydetmek çağıranın işidir (aynı transaction).
    /// studentIds boşsa tüm öğrencilere bakılır (OBİS senkronizasyonu).
    /// </summary>
    /// <returns>Öğrenci başına iptal edilen randevu sayısı ("danışmanınız değişti" bildiriminde belirtilir).</returns>
    public static async Task<IReadOnlyDictionary<int, int>> CancelForEndedAssignmentsAsync(
        IApplicationDbContext db, IReadOnlyCollection<int>? studentIds, DateTime now, DateTime utcNow, CancellationToken cancellationToken)
    {
        var query = db.Appointments
            .Where(HoldsSlot())
            .Where(NotStarted(now))
            .Where(a => !db.AdvisorAssignments.Any(x => x.StudentId == a.StudentId && x.AdvisorId == a.AdvisorId && x.EndDate == null));
        if (studentIds is not null)
        {
            query = query.Where(a => studentIds.Contains(a.StudentId));
        }

        var appointments = await query.ToListAsync(cancellationToken);
        foreach (var appointment in appointments)
        {
            appointment.Status = AppointmentStatus.Cancelled;
            appointment.CancelledByRole = SystemActor;
            appointment.ResponseNote = "Danışmanınız değiştiği için randevu iptal edildi.";
            appointment.UpdatedAt = utcNow;
        }
        return appointments.GroupBy(a => a.StudentId).ToDictionary(g => g.Key, g => g.Count());
    }

    /// <summary>Sistemin yaptığı iptallerde CancelledByRole değeri.</summary>
    public const string SystemActor = "System";
}
