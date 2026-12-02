using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OgrenciDanismanlik.Application.Appointments;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Notifications;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>
/// Danışman atamaları yalnızca OBİS'ten gelir (6.2). Danışman değişikliğinin sonuçlarını (eski notların görünürlüğü,
/// açık randevuların iptali, bildirimler) sınayan testler değişikliği bu yardımcıyla kurar. Yardımcı,
/// ObisSyncService.SyncAssignmentsAsync'in danışman değiştirirken yaptığı adımları aynı sırayla uygular:
/// eski atamayı kapat, OBİS kaynaklı yenisini aç, eski danışmanla açık randevuları iptal et, bildirimleri üret.
/// (Senkronizasyonun kendisi ObisSyncServiceTests'te sınanır.)
/// </summary>
public static class TestObis
{
    public static async Task ReassignAsync(ApiFactory factory, IReadOnlyCollection<int> studentIds, int advisorId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        var clock = scope.ServiceProvider.GetRequiredService<IAppClock>();
        var today = clock.Today;

        var active = await db.AdvisorAssignments.Where(a => studentIds.Contains(a.StudentId) && a.EndDate == null).ToListAsync();
        var changes = new List<AdvisorChange>();
        var toCreate = new List<AdvisorAssignment>();
        foreach (var studentId in studentIds)
        {
            var current = active.SingleOrDefault(a => a.StudentId == studentId);
            if (current?.AdvisorId == advisorId)
            {
                continue;
            }
            if (current is not null)
            {
                current.EndDate = current.StartDate > today ? current.StartDate : today;
            }
            changes.Add(new AdvisorChange(studentId, current?.AdvisorId, advisorId));
            toCreate.Add(new AdvisorAssignment { StudentId = studentId, AdvisorId = advisorId, StartDate = today, Source = AssignmentSource.Obis });
        }

        // Önce eskiler kapatılır, sonra yeniler eklenir ("tek aktif atama" index'i)
        await db.SaveChangesAsync();
        db.AdvisorAssignments.AddRange(toCreate);
        await db.SaveChangesAsync();

        var cancelled = await AppointmentQueries.CancelForEndedAssignmentsAsync(db, studentIds: null, clock.LocalNow, clock.UtcNow, default);
        await scope.ServiceProvider.GetRequiredService<INotifier>().AdvisorsChangedAsync(changes, cancelled);
        await db.SaveChangesAsync();
    }
}
