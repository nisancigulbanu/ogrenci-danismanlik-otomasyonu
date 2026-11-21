using OgrenciDanismanlik.Application.Common;

namespace OgrenciDanismanlik.Application.MeetingNotes;

/// <summary>
/// Öğrencinin görebildiği notlar: yalnızca kendisiyle paylaşılanlar (K-20), eski danışmanlarınınkiler dahil, en yeni önce.
/// Not listesi uç noktası ve öğrenci ana sayfası aynı sorguyu kullanır. Erişim kontrolü çağıranın işidir.
/// </summary>
public static class SharedNoteQueries
{
    public static IQueryable<SharedNoteSummary> ForStudent(IApplicationDbContext db, int studentId) =>
        db.MeetingNotes
            .Where(n => n.StudentId == studentId && n.IsSharedWithStudent)
            .OrderByDescending(n => n.MeetingDate).ThenByDescending(n => n.Id)
            .Select(n => new SharedNoteSummary(
                n.Id,
                n.MeetingDate,
                n.MeetingType,
                n.Topic,
                n.Summary,
                n.Decision,
                n.NextStep,
                n.Advisor.Title + " " + n.Advisor.FirstName + " " + n.Advisor.LastName));
}
