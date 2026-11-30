namespace OgrenciDanismanlik.Domain.Enums;

/// <summary>
/// Öğrencinin OBİS'teki öğrenim durumu. Veritabanında ad olarak ("Active", "Erasmus") saklanır (en fazla 30 karakter);
/// değer adları değiştirilirse mevcut kayıtlar için migration gerekir.
/// "Mezun olabilir" bir durum değil, ayrı bir işarettir (<c>Student.CanGraduate</c>): örneğin Erasmus'taki bir öğrenci
/// aynı anda mezuniyet şartlarını sağlamış olabilir.
/// </summary>
public enum StudentStatus
{
    Active,
    Frozen,
    Graduated,

    /// <summary>Kaydı silinmiş / ilişiği kesilmiş (pasif).</summary>
    Withdrawn,

    /// <summary>Erasmus değişim programıyla yurt dışında.</summary>
    Erasmus,

    /// <summary>Farabi değişim programıyla yurt içinde başka üniversitede.</summary>
    Farabi,

    /// <summary>Mevlana değişim programıyla yurt dışında.</summary>
    Mevlana,

    /// <summary>Yatay geçişle başka bir programa/üniversiteye geçmiş.</summary>
    TransferredOut,

    /// <summary>Disiplin cezası olarak okuldan uzaklaştırılmış (ceza süresince).</summary>
    DisciplinarySuspension
}
