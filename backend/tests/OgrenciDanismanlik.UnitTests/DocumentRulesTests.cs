using OgrenciDanismanlik.Application.Documents;
using OgrenciDanismanlik.Domain.Enums;
using static OgrenciDanismanlik.Application.Documents.DocumentRules;

namespace OgrenciDanismanlik.UnitTests;

public class DocumentRulesTests
{
    private static readonly byte[] Pdf = "%PDF-1.7\n"u8.ToArray();
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00];
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10];
    private static readonly byte[] Exe = "MZ\x90\0\x03\0\0\0"u8.ToArray();

    // --- İmza ---

    [Fact]
    public void Detects_file_kinds_from_header()
    {
        Assert.Equal(DocumentFileKind.Pdf, DetectFileKind(Pdf));
        Assert.Equal(DocumentFileKind.Png, DetectFileKind(Png));
        Assert.Equal(DocumentFileKind.Jpeg, DetectFileKind(Jpeg));
    }

    [Fact]
    public void Unknown_or_short_content_is_not_detected()
    {
        Assert.Null(DetectFileKind(Exe));
        Assert.Null(DetectFileKind([]));
        Assert.Null(DetectFileKind("%PD"u8));            // eksik imza
        Assert.Null(DetectFileKind(Png.AsSpan(0, 4)));   // PNG imzasının yarısı
        Assert.Null(DetectFileKind("hello"u8));
    }

    [Theory]
    [InlineData(DocumentFileKind.Pdf, "application/pdf")]
    [InlineData(DocumentFileKind.Jpeg, "image/jpeg")]
    [InlineData(DocumentFileKind.Png, "image/png")]
    public void Content_type_comes_from_detected_kind(DocumentFileKind kind, string expected) =>
        Assert.Equal(expected, ContentTypeOf(kind));

    // --- Dosya denetimi ---

    [Theory]
    [InlineData("staj.pdf", DocumentFileKind.Pdf)]
    [InlineData("STAJ.PDF", DocumentFileKind.Pdf)]
    [InlineData("foto.jpg", DocumentFileKind.Jpeg)]
    [InlineData("foto.JPEG", DocumentFileKind.Jpeg)]
    [InlineData("tarama.png", DocumentFileKind.Png)]
    public void Matching_extension_and_signature_is_valid(string name, DocumentFileKind kind) =>
        Assert.Null(ValidateFile(name, 1024, kind));

    [Fact]
    public void Extension_must_match_signature()
    {
        Assert.NotNull(ValidateFile("staj.pdf", 1024, DocumentFileKind.Png));   // PNG'nin adı .pdf yapılmış
        Assert.NotNull(ValidateFile("staj.pdf", 1024, null));                   // .pdf adlı program dosyası
        Assert.NotNull(ValidateFile("foto.png", 1024, DocumentFileKind.Jpeg));
    }

    [Theory]
    [InlineData("belge.docx")]
    [InlineData("belge.exe")]
    [InlineData("belge")]
    [InlineData("belge.pdf.exe")]
    public void Unsupported_extensions_are_rejected(string name) =>
        Assert.NotNull(ValidateFile(name, 1024, DocumentFileKind.Pdf));

    [Fact]
    public void Size_limit_is_ten_megabytes_inclusive()
    {
        Assert.Null(ValidateFile("a.pdf", MaxFileBytes, DocumentFileKind.Pdf));
        Assert.NotNull(ValidateFile("a.pdf", MaxFileBytes + 1, DocumentFileKind.Pdf));
        Assert.Equal(10 * 1024 * 1024, MaxFileBytes);
    }

    [Fact]
    public void Empty_file_is_rejected() => Assert.NotNull(ValidateFile("a.pdf", 0, DocumentFileKind.Pdf));

    // --- Tür ve açıklama ---

    [Fact]
    public void Other_type_requires_description()
    {
        Assert.NotNull(ValidateDetails(DocumentType.Other, null));
        Assert.NotNull(ValidateDetails(DocumentType.Other, "   "));
        Assert.Null(ValidateDetails(DocumentType.Other, "Burs başvuru formu"));
    }

    [Theory]
    [InlineData(DocumentType.Internship)]
    [InlineData(DocumentType.Petition)]
    [InlineData(DocumentType.CourseExemption)]
    public void Other_types_do_not_require_description(DocumentType type) => Assert.Null(ValidateDetails(type, null));

    [Fact]
    public void Description_length_and_type_are_checked()
    {
        Assert.NotNull(ValidateDetails(DocumentType.Petition, new string('a', DescriptionMaxLength + 1)));
        Assert.Null(ValidateDetails(DocumentType.Petition, new string('a', DescriptionMaxLength)));
        Assert.NotNull(ValidateDetails((DocumentType)99, "x"));
    }

    // --- Görünen ad ---

    [Theory]
    [InlineData(@"C:\fakepath\staj_kabul.pdf", "staj_kabul.pdf")]
    [InlineData("../../etc/passwd.pdf", "passwd.pdf")]
    [InlineData("klasör/alt/dilekçe.pdf", "dilekçe.pdf")]
    [InlineData("  ", "belge")]
    [InlineData("a\u0000b\u001F.pdf", "ab.pdf")]
    public void Display_name_drops_path_and_control_characters(string input, string expected) =>
        Assert.Equal(expected, SafeDisplayName(input));

    [Fact]
    public void Long_display_name_keeps_extension()
    {
        var name = SafeDisplayName(new string('x', 300) + ".pdf");
        Assert.Equal(FileNameMaxLength, name.Length);
        Assert.EndsWith(".pdf", name);
    }

    // --- Sınır ---

    [Theory]
    [InlineData(0, true)]
    [InlineData(9, true)]
    [InlineData(10, false)]
    public void Pending_limit_is_ten(int pending, bool expected) => Assert.Equal(expected, CanOpenNewPending(pending));

    // --- İnceleme, silme, düzeltme ---

    [Theory]
    [InlineData(DocumentStatus.Pending, true)]
    [InlineData(DocumentStatus.Reviewed, false)]
    [InlineData(DocumentStatus.CorrectionRequested, false)]
    public void Only_pending_documents_are_reviewed(DocumentStatus status, bool expected) =>
        Assert.Equal(expected, CanReview(status));

    [Fact]
    public void Correction_request_requires_note()
    {
        Assert.NotNull(ValidateReview(DocumentStatus.CorrectionRequested, null));
        Assert.NotNull(ValidateReview(DocumentStatus.CorrectionRequested, "  "));
        Assert.Null(ValidateReview(DocumentStatus.CorrectionRequested, "İmza eksik."));
        Assert.Null(ValidateReview(DocumentStatus.Reviewed, null));
        Assert.NotNull(ValidateReview(DocumentStatus.Pending, "x"));
        Assert.NotNull(ValidateReview(DocumentStatus.Reviewed, new string('a', ReviewNoteMaxLength + 1)));
    }

    [Theory]
    [InlineData(DocumentStatus.Pending, true, true)]
    [InlineData(DocumentStatus.Pending, false, false)]
    [InlineData(DocumentStatus.Reviewed, true, false)]
    [InlineData(DocumentStatus.CorrectionRequested, true, false)]
    public void Only_owner_deletes_pending_document(DocumentStatus status, bool isOwner, bool expected) =>
        Assert.Equal(expected, CanDelete(status, isOwner));

    [Theory]
    [InlineData(DocumentStatus.CorrectionRequested, false, true)]
    [InlineData(DocumentStatus.CorrectionRequested, true, false)]
    [InlineData(DocumentStatus.Pending, false, false)]
    [InlineData(DocumentStatus.Reviewed, false, false)]
    public void Only_correction_requested_document_without_replacement_can_be_replaced(
        DocumentStatus status, bool hasReplacement, bool expected) =>
        Assert.Equal(expected, CanReplace(status, hasReplacement));

    [Theory]
    [InlineData(DocumentStatus.Pending, false, EffectiveDocumentStatus.Pending)]
    [InlineData(DocumentStatus.Reviewed, false, EffectiveDocumentStatus.Reviewed)]
    [InlineData(DocumentStatus.CorrectionRequested, false, EffectiveDocumentStatus.CorrectionRequested)]
    [InlineData(DocumentStatus.CorrectionRequested, true, EffectiveDocumentStatus.Replaced)]
    public void Effective_status(DocumentStatus status, bool hasReplacement, EffectiveDocumentStatus expected) =>
        Assert.Equal(expected, EffectiveStatus(status, hasReplacement));
}
