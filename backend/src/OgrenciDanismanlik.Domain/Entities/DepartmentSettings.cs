using OgrenciDanismanlik.Domain.Common;

namespace OgrenciDanismanlik.Domain.Entities;

/// <summary>
/// Bölüm ayarları: bölüm yetkilisi değiştirir (rapor Bölüm 4). Kayıt yoksa varsayılanlar kullanılır.
/// Departments OBİS'ten geldiği ve uygulama ona yazmadığı için bu ayarlar ayrı tabloda tutulur.
/// Değişiklikler audit log'a yazılır.
/// </summary>
public class DepartmentSettings : IAuditedEntity
{
    public int DepartmentId { get; set; }

    /// <summary>GANO bu değerin altındaysa uyarı (eşit olması uyarı değildir).</summary>
    public decimal GpaThreshold { get; set; }

    /// <summary>Mezuniyet için gereken toplam AKTS (öğrencinin AKTS'si "182 / 240" biçiminde gösterilir).</summary>
    public int GraduationEcts { get; set; }

    public DateTime UpdatedAt { get; set; }

    public Department Department { get; set; } = null!;
}
