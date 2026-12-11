using OgrenciDanismanlik.Application.Appointments;
using OgrenciDanismanlik.Application.Documents;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.UnitTests;

/// <summary>Belge kategorileri ve dönem sonu arşivinin kuralları (8.6).</summary>
public class DocumentCategoryRulesTests
{
    private static readonly DateOnly Today = new(2027, 5, 10);

    [Theory]
    [InlineData("2027-05-11", "2027-06-01", false, DocumentCategoryState.Upcoming)]
    [InlineData("2027-05-10", "2027-05-10", false, DocumentCategoryState.Open)]   // açılış ve son gün dahil
    [InlineData("2027-05-01", "2027-05-31", false, DocumentCategoryState.Open)]
    [InlineData("2027-05-01", "2027-05-09", false, DocumentCategoryState.Closed)]
    [InlineData("2027-05-01", "2027-05-31", true, DocumentCategoryState.Closed)]  // danışman erken kapattı
    [InlineData("2027-06-01", "2027-06-30", true, DocumentCategoryState.Closed)]
    public void State_follows_dates_and_early_closing(string opens, string closes, bool closedEarly, DocumentCategoryState expected) =>
        Assert.Equal(expected, DocumentCategoryRules.StateOf(DateOnly.Parse(opens), DateOnly.Parse(closes),
            closedEarly ? DateTime.UtcNow : null, Today));

    [Fact]
    public void Valid_category_passes()
    {
        Assert.Null(DocumentCategoryRules.Validate("Staj defteri", null, Today, Today.AddDays(30), 3, Today));
        Assert.Null(DocumentCategoryRules.Validate("Staj defteri", "", Today.AddDays(5), Today.AddDays(5), 1, Today));
        Assert.Null(DocumentCategoryRules.Validate("Staj defteri", null, Today, Today.AddDays(365), 1, Today));   // 366 gün
    }

    [Theory]
    [InlineData(null, "Kategorinin adını yazın.")]
    [InlineData("   ", "Kategorinin adını yazın.")]
    public void Name_is_required(string? name, string message) =>
        Assert.Equal(message, DocumentCategoryRules.Validate(name, null, Today, Today.AddDays(1), 1, Today));

    [Fact]
    public void Lengths_dates_and_students_are_limited()
    {
        Assert.Contains("100", DocumentCategoryRules.Validate(new string('a', 101), null, Today, Today, 1, Today));
        Assert.Contains("300", DocumentCategoryRules.Validate("A", new string('a', 301), Today, Today, 1, Today));
        Assert.Equal("Son gün, açılış gününden önce olamaz.",
            DocumentCategoryRules.Validate("A", null, Today, Today.AddDays(-1), 1, Today));
        Assert.Equal("Kategori en fazla bir yıl açık kalabilir.",
            DocumentCategoryRules.Validate("A", null, Today, Today.AddDays(366), 1, Today));
        Assert.Equal("Son gün geçmişte olamaz.",
            DocumentCategoryRules.Validate("A", null, Today.AddDays(-10), Today.AddDays(-1), 1, Today));
        Assert.Equal("Kategorinin açılacağı en az bir öğrenci seçin.",
            DocumentCategoryRules.Validate("A", null, Today, Today, 0, Today));
        Assert.Contains("500", DocumentCategoryRules.Validate("A", null, Today, Today, 501, Today));
    }

    [Fact]
    public void Past_deadline_is_allowed_when_editing_without_changing_it()
    {
        // Son günü geçmiş kategorinin adı düzeltilebilir; son gün değişmediği sürece "geçmişte" hatası verilmez
        Assert.Null(DocumentCategoryRules.Validate("A", null, Today.AddDays(-10), Today.AddDays(-1), 1, Today, closesOnChanged: false));
    }

    [Theory]
    [InlineData(DocumentCategoryState.Open, null)]
    [InlineData(DocumentCategoryState.Upcoming, "Bu kategori henüz yüklemeye açılmadı.")]
    [InlineData(DocumentCategoryState.Closed, "Bu kategorinin yükleme süresi doldu.")]
    public void Upload_requires_open_category(DocumentCategoryState state, string? message) =>
        Assert.Equal(message, DocumentCategoryRules.ValidateUpload(state));

    [Fact]
    public void Submission_status_comes_from_latest_unreplaced_document()
    {
        var t = new DateTime(2027, 5, 1, 9, 0, 0, DateTimeKind.Utc);
        Assert.Equal(CategorySubmissionStatus.NotSubmitted, DocumentCategoryRules.SubmissionStatus([]));
        Assert.Equal(CategorySubmissionStatus.Pending, DocumentCategoryRules.SubmissionStatus([
            (DocumentStatus.CorrectionRequested, t, true),
            (DocumentStatus.Pending, t.AddDays(1), false)]));
        Assert.Equal(CategorySubmissionStatus.CorrectionRequested, DocumentCategoryRules.SubmissionStatus([
            (DocumentStatus.Reviewed, t, false),
            (DocumentStatus.CorrectionRequested, t.AddDays(1), false)]));
        Assert.Equal(CategorySubmissionStatus.Reviewed, DocumentCategoryRules.SubmissionStatus([
            (DocumentStatus.CorrectionRequested, t, true),
            (DocumentStatus.Reviewed, t.AddDays(2), false)]));
    }

    [Theory]
    [InlineData("2027-01-31", DocumentStatus.Reviewed, false, true)]
    [InlineData("2027-01-31", DocumentStatus.CorrectionRequested, true, true)]
    [InlineData("2027-01-31", DocumentStatus.CorrectionRequested, false, false)]   // düzeltme bekleniyor
    [InlineData("2027-01-31", DocumentStatus.Pending, false, false)]               // inceleme bekleniyor
    [InlineData("2027-02-01", DocumentStatus.Reviewed, false, false)]              // bu dönemin belgesi
    public void Archive_keeps_open_work_in_the_list(string uploadedOn, DocumentStatus status, bool replaced, bool expected) =>
        Assert.Equal(expected, DocumentCategoryRules.IsArchived(DateOnly.Parse(uploadedOn), new DateOnly(2027, 2, 1), status, replaced));

    [Fact]
    public void New_uploads_accept_only_other()
    {
        Assert.Null(DocumentRules.ValidateNewUploadType(DocumentType.Other));
        Assert.Equal("Belgeyi yükleyeceğiniz kategoriyi seçin.", DocumentRules.ValidateNewUploadType(DocumentType.Category));
        Assert.StartsWith("Bu belge türü artık kullanılmıyor", DocumentRules.ValidateNewUploadType(DocumentType.Internship));
        Assert.Equal("Geçerli bir belge türü seçin.", DocumentRules.ValidateNewUploadType((DocumentType)99));
    }

    [Fact]
    public void Term_span_uses_month_rule_without_obis_terms()
    {
        Assert.Equal((new DateOnly(2026, 9, 1), new DateOnly(2027, 1, 31)),
            AvailabilityTermRules.Span(new AvailabilityTermKey("2026-2027", TermSeason.Fall), []));
        Assert.Equal((new DateOnly(2027, 2, 1), new DateOnly(2027, 8, 31)),
            AvailabilityTermRules.Span(new AvailabilityTermKey("2026-2027", TermSeason.Spring), []));
    }

    [Fact]
    public void Term_span_follows_obis_term_dates()
    {
        // OBİS güz dönemi 15 Eylül – 10 Şubat: güz 15 Şubat'a değil 10 Şubat'a kadar sürer, öncesi önceki baharda kalır
        TermPeriod[] known = [new("2026-2027", TermSeason.Fall, new DateOnly(2026, 9, 15), new DateOnly(2027, 2, 10))];

        Assert.Equal((new DateOnly(2026, 9, 1), new DateOnly(2027, 2, 10)),
            AvailabilityTermRules.Span(new AvailabilityTermKey("2026-2027", TermSeason.Fall), known));
        Assert.Equal((new DateOnly(2027, 2, 11), new DateOnly(2027, 8, 31)),
            AvailabilityTermRules.Span(new AvailabilityTermKey("2026-2027", TermSeason.Spring), known));
    }
}
