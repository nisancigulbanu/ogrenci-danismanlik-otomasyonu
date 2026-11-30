using OgrenciDanismanlik.Application.Documents;
using OgrenciDanismanlik.Application.InfoForms;

namespace OgrenciDanismanlik.UnitTests;

/// <summary>Fotoğraf kuralları (5.6): yalnızca JPG/PNG, en fazla 2 MB.</summary>
public class PhotoRulesTests
{
    [Theory]
    [InlineData(DocumentFileKind.Jpeg)]
    [InlineData(DocumentFileKind.Png)]
    public void Jpeg_and_png_up_to_2_mb_are_accepted(DocumentFileKind kind)
    {
        Assert.Null(PhotoRules.Validate(PhotoRules.MaxBytes, kind));
    }

    [Fact]
    public void Pdf_and_unknown_content_are_rejected()
    {
        Assert.Equal("Fotoğraf JPG veya PNG biçiminde olmalıdır.", PhotoRules.Validate(100, DocumentFileKind.Pdf));
        Assert.Equal("Fotoğraf JPG veya PNG biçiminde olmalıdır.", PhotoRules.Validate(100, null));
    }

    [Fact]
    public void Size_limits_are_checked_first()
    {
        Assert.Equal("Fotoğraf dosyası boş.", PhotoRules.Validate(0, DocumentFileKind.Png));
        Assert.Equal("Fotoğraf en fazla 2 MB olabilir.", PhotoRules.Validate(PhotoRules.MaxBytes + 1, DocumentFileKind.Png));
    }
}
