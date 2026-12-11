namespace OgrenciDanismanlik.Domain.Enums;

/// <summary>
/// Belgenin türü. 8.6'dan beri öğrenci yalnızca danışmanının açtığı bir kategoriye (Category) ya da "Diğer"e yükler;
/// "Diğer" seçilince açıklama zorunludur. Staj / Dilekçe / Ders muafiyeti yalnızca eski belgelerde görünür (tasarım 14).
/// </summary>
public enum DocumentType
{
    Internship,
    Petition,
    CourseExemption,
    Other,

    /// <summary>Danışmanın açtığı kategoriye yüklenen belge (Document.DocumentCategoryId dolu).</summary>
    Category
}
