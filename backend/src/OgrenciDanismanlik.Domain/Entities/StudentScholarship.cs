using OgrenciDanismanlik.Domain.Common;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Domain.Entities;

/// <summary>
/// Öğrencinin aldığı bir burs ya da kredi (5.5): her kurum ayrı satırdır. Projenin kendi verisidir; satırları yalnızca
/// öğrenci ekler ve siler. Bilgi formundan bağımsız kaydedilir: form yeniden kaydedilince satırlar etkilenmez.
/// Tutar kişisel mali bilgi olduğu için değerler işlem kaydına yazılmaz.
/// </summary>
[AuditMasked]
public class StudentScholarship : IAuditedEntity
{
    public int Id { get; set; }
    public int StudentId { get; set; }
    public ScholarshipType Type { get; set; }

    /// <summary>Yalnızca "Diğer" satırlarında dolu (KYK satırlarının adı sabittir).</summary>
    public string? InstitutionName { get; set; }

    /// <summary>Aylık tutar (TL).</summary>
    public decimal MonthlyAmount { get; set; }

    /// <summary>Geri ödemeli (kredi) mi? KYK'da türden gelir; "Diğer"de öğrenci seçer. Burs puanlamasında kullanılır.</summary>
    public bool IsRepayable { get; set; }

    public DateTime CreatedAt { get; set; }

    public Student Student { get; set; } = null!;
}
