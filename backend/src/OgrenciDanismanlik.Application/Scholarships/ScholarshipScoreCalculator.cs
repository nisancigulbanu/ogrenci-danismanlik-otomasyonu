using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Common;

namespace OgrenciDanismanlik.Application.Scholarships;

public interface IScholarshipScoreCalculator
{
    /// <summary>Verilen öğrencilerin burs puanı (yetki denetimi çağıranın işidir). Toplu: dört sorguyla hesaplanır.</summary>
    Task<IReadOnlyDictionary<int, ScholarshipScore>> CalculateAsync(IReadOnlyCollection<int> studentIds, CancellationToken cancellationToken = default);
}

/// <summary>
/// Burs puanının tek hesap noktası (5.7–5.8): öğrenci detayı, öğrenci listesi, puan filtreleri ve Excel aynı sonucu verir.
/// Puan saklanmaz; OBİS verisi, bilgi formu, burs satırları ve öğrencinin bölümünün ayarlarından hesaplanır.
/// </summary>
public class ScholarshipScoreCalculator(IApplicationDbContext db) : IScholarshipScoreCalculator
{
    public async Task<IReadOnlyDictionary<int, ScholarshipScore>> CalculateAsync(
        IReadOnlyCollection<int> studentIds, CancellationToken cancellationToken = default)
    {
        if (studentIds.Count == 0)
        {
            return new Dictionary<int, ScholarshipScore>();
        }
        var ids = studentIds.Distinct().ToList();

        var students = await db.Students.AsNoTracking()
            .Where(s => ids.Contains(s.Id))
            .Select(s => new { s.Id, s.DepartmentId, s.ClassYear, s.Gpa, s.HasDisciplinaryPenalty, s.ExceedsNormalDuration })
            .ToListAsync(cancellationToken);
        // Yalnızca gönderilmiş form puanlanır (8.2); taslağın bilgisi henüz beyan edilmedi
        var forms = await db.StudentInfoForms.AsNoTracking()
            .Where(f => ids.Contains(f.StudentId) && f.SubmittedAt != null)
            .ToDictionaryAsync(f => f.StudentId, cancellationToken);
        var scholarships = (await db.StudentScholarships.AsNoTracking()
                .Where(s => ids.Contains(s.StudentId))
                .ToListAsync(cancellationToken))
            .ToLookup(s => s.StudentId);
        var departmentIds = students.Select(s => s.DepartmentId).Distinct().ToList();
        var settings = await db.ScholarshipScoringSettings.AsNoTracking()
            .Where(s => departmentIds.Contains(s.DepartmentId))
            .ToDictionaryAsync(s => s.DepartmentId, cancellationToken);

        return students.ToDictionary(
            s => s.Id,
            s =>
            {
                var config = settings.TryGetValue(s.DepartmentId, out var row)
                    ? ScholarshipScoringSettingsMap.ToConfig(row)
                    : ScholarshipScoringConfig.Defaults;
                return ScholarshipScoring.Calculate(config, new ScoringInput(
                    s.Id, s.ClassYear, s.Gpa, s.HasDisciplinaryPenalty, s.ExceedsNormalDuration,
                    forms.GetValueOrDefault(s.Id), scholarships[s.Id].ToList()));
            });
    }
}
