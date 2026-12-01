using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Common;

namespace OgrenciDanismanlik.Application.Settings;

/// <summary>Bölüm ayarlarının değerleri: GANO uyarı eşiği ve mezuniyet için gereken AKTS.</summary>
public sealed record DepartmentSettingsValues(decimal GpaThreshold, int GraduationEcts);

/// <summary>Bölüm ayarı kuralları. Veritabanına bağımlı değildir; birim testiyle sınanır.</summary>
public static class DepartmentSettingsRules
{
    public const decimal MaxGpaThreshold = 4.00m;
    public const int MaxGraduationEcts = 400;

    /// <summary>Bölüm ayar kaydı yoksa: GANO 2.00 altı uyarı, mezuniyet 240 AKTS (4 yıllık lisans).</summary>
    public static readonly DepartmentSettingsValues Defaults = new(2.00m, 240);

    /// <summary>Değerleri doğrular; geçerliyse null, değilse Türkçe hata mesajı.</summary>
    public static string? Validate(DepartmentSettingsValues values)
    {
        if (values.GpaThreshold <= 0 || values.GpaThreshold > MaxGpaThreshold)
        {
            return $"GANO eşiği 0.00'dan büyük ve en fazla {MaxGpaThreshold:0.00} olmalıdır.";
        }
        if (decimal.Round(values.GpaThreshold, 2) != values.GpaThreshold)
        {
            return "GANO eşiği en fazla iki ondalık basamak içerebilir.";
        }
        if (values.GraduationEcts is < 1 or > MaxGraduationEcts)
        {
            return $"Mezuniyet AKTS'si 1 ile {MaxGraduationEcts} arasında olmalıdır.";
        }
        return null;
    }
}

/// <summary>Bölüm ayarlarını okuma (kayıt yoksa varsayılanlar). Ayar okuyan her servis bunu kullanır.</summary>
public static class DepartmentSettingsQueries
{
    public static async Task<DepartmentSettingsValues> GetDepartmentSettingsAsync(
        this IApplicationDbContext db, int departmentId, CancellationToken cancellationToken = default) =>
        await db.DepartmentSettings.AsNoTracking()
            .Where(s => s.DepartmentId == departmentId)
            .Select(s => new DepartmentSettingsValues(s.GpaThreshold, s.GraduationEcts))
            .SingleOrDefaultAsync(cancellationToken)
        ?? DepartmentSettingsRules.Defaults;

    /// <summary>Ayar kaydı olan bölümler; olmayanlar için çağıran <see cref="DepartmentSettingsRules.Defaults"/> kullanır.</summary>
    public static async Task<Dictionary<int, DepartmentSettingsValues>> GetAllDepartmentSettingsAsync(
        this IApplicationDbContext db, CancellationToken cancellationToken = default) =>
        await db.DepartmentSettings.AsNoTracking()
            .ToDictionaryAsync(s => s.DepartmentId, s => new DepartmentSettingsValues(s.GpaThreshold, s.GraduationEcts), cancellationToken);
}
