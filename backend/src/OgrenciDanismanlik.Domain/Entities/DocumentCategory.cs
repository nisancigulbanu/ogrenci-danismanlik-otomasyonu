using OgrenciDanismanlik.Domain.Common;

namespace OgrenciDanismanlik.Domain.Entities;

/// <summary>
/// Danışmanın istediği belge için açtığı kategori (8.6), ör. "Staj defteri", 1 Haz – 30 Eyl 2027. Seçilen öğrenciler
/// bu tarih aralığında belgeyi bu kategoriye yükler. Kategori danışmana aittir; öğrencinin danışmanı değişirse öğrenci
/// eski danışmanın kategorilerini görmez, yüklediği belgeler kategori adıyla kalır.
/// Belgesi olan kategori silinmez, yalnızca kapatılır (ClosedAt).
/// </summary>
public class DocumentCategory : IAuditedEntity
{
    public int Id { get; set; }
    public int AdvisorId { get; set; }
    public required string Name { get; set; }
    public string? Description { get; set; }

    /// <summary>Yüklemenin açıldığı ilk gün (uygulamanın saat dilimine göre, dahil).</summary>
    public DateOnly OpensOn { get; set; }

    /// <summary>Yüklemenin açık olduğu son gün (dahil).</summary>
    public DateOnly ClosesOn { get; set; }

    /// <summary>Danışman kategoriyi son günden önce kapattıysa (UTC).</summary>
    public DateTime? ClosedAt { get; set; }

    /// <summary>Danışman isterse dönem sonunda eski kategoriyi arşivleyip aktif kategori listesinden kaldırabilir.</summary>
    public bool IsArchived { get; set; }

    public DateTime CreatedAt { get; set; }

    public Advisor Advisor { get; set; } = null!;
    public ICollection<DocumentCategoryStudent> Students { get; set; } = [];
}

/// <summary>Kategorinin açıldığı öğrenci (danışmanın seçtiği öğrenciler).</summary>
public class DocumentCategoryStudent : IAuditedEntity
{
    public int DocumentCategoryId { get; set; }
    public int StudentId { get; set; }

    /// <summary>Öğrencinin kategoriye eklendiği an (UTC); bildirim bu anda gider.</summary>
    public DateTime AddedAt { get; set; }

    public DocumentCategory DocumentCategory { get; set; } = null!;
    public Student Student { get; set; } = null!;
}
