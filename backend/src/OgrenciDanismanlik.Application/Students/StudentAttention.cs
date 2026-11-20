using System.Linq.Expressions;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Domain.Entities;

namespace OgrenciDanismanlik.Application.Students;

/// <summary>
/// "Dikkat" tanımının tek noktası (öğrenci listesi ve danışman paneli aynı ifadeyi kullanır; sayılar hep tutarlı kalır).
/// Dikkat = kapanmamış uyarı VEYA en son görüşme notunda takip işareti (elle takip, rapor F7).
/// İfadeler veritabanında (SQL) çalışır.
/// </summary>
public static class StudentAttention
{
    /// <summary>Öğrencinin en son görüşme notunda (tarih, sonra Id sırasıyla) takip işareti var.</summary>
    public static Expression<Func<Student, bool>> LatestNoteRequiresFollowUp(IApplicationDbContext db) => s =>
        db.MeetingNotes.Where(n => n.StudentId == s.Id)
            .OrderByDescending(n => n.MeetingDate).ThenByDescending(n => n.Id)
            .Select(n => n.RequiresFollowUp)
            .FirstOrDefault();

    /// <summary>Kapanmamış uyarı veya en son notta takip işareti.</summary>
    public static Expression<Func<Student, bool>> RequiresAttention(IApplicationDbContext db) => s =>
        db.Alerts.Any(a => a.StudentId == s.Id && a.ResolvedAt == null) ||
        db.MeetingNotes.Where(n => n.StudentId == s.Id)
            .OrderByDescending(n => n.MeetingDate).ThenByDescending(n => n.Id)
            .Select(n => n.RequiresFollowUp)
            .FirstOrDefault();

    /// <summary>Dikkat gerektirmeyenler ("Normal" filtresi): RequiresAttention ifadesinin tersi.</summary>
    public static Expression<Func<Student, bool>> NotRequiresAttention(IApplicationDbContext db)
    {
        var requiresAttention = RequiresAttention(db);
        return Expression.Lambda<Func<Student, bool>>(Expression.Not(requiresAttention.Body), requiresAttention.Parameters);
    }
}
