namespace OgrenciDanismanlik.Domain.Enums;

/// <summary>Otomatik uyarı türü (rapor F7). Eşikler bölüm ayarlarından gelir.</summary>
public enum AlertType
{
    /// <summary>GANO eşiğin altında.</summary>
    LowGpa,

    /// <summary>Bir derste devamsızlık sınırına yaklaşıldı veya sınır aşıldı.</summary>
    AbsenceNearLimit,

    /// <summary>Ders, eşikteki sayıda veya daha fazla kez alınıyor.</summary>
    CourseRepeat,

    /// <summary>Yarıyılı geçmiş, bu dönem açılmış ama alınmamış zorunlu dersler (müfredata göre).</summary>
    MissingMandatoryCourses
}
