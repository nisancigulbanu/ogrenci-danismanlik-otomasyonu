using ClosedXML.Excel;
using OgrenciDanismanlik.Application.MeetingNotes;
using OgrenciDanismanlik.Domain.Enums;
using OgrenciDanismanlik.Infrastructure.Export;

namespace OgrenciDanismanlik.UnitTests;

/// <summary>Görüşmeler Excel'i (8.4): tarih aralığı ve satır sınırı kuralları, dosyanın sayfaları ve biçimi.</summary>
public class MeetingNoteExportTests
{
    private static readonly DateOnly Day = new(2026, 12, 6);

    [Fact]
    public void Range_start_after_end_is_rejected()
    {
        Assert.Equal("Başlangıç tarihi bitiş tarihinden sonra olamaz.", MeetingNoteExportRules.ValidateRange(Day, Day.AddDays(-1)));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void Open_or_same_day_ranges_are_valid(bool hasFrom, bool hasTo)
    {
        Assert.Null(MeetingNoteExportRules.ValidateRange(hasFrom ? Day : null, hasTo ? Day : null));
    }

    [Fact]
    public void Row_limit_allows_the_maximum_and_rejects_more()
    {
        Assert.Null(MeetingNoteExportRules.ValidateCount(MeetingNoteExportRules.MaxRows));
        Assert.Equal("Çok fazla görüşme var; tarih aralığını ya da filtreleri daraltın.",
            MeetingNoteExportRules.ValidateCount(MeetingNoteExportRules.MaxRows + 1));
        Assert.Equal(10_000, MeetingNoteExportRules.MaxRows);
    }

    [Theory]
    [InlineData(null, null, "tümü")]
    [InlineData("2026-09-15", "2027-01-31", "2026-09-15..2027-01-31")]
    [InlineData("2026-09-15", null, "2026-09-15..")]
    [InlineData(null, "2027-01-31", "..2027-01-31")]
    public void Range_is_described_for_the_audit_log(string? from, string? to, string expected)
    {
        Assert.Equal(expected, MeetingNoteExportRules.DescribeRange(Parse(from), Parse(to)));
    }

    [Fact]
    public void Workbook_has_notes_summary_and_info_sheets()
    {
        var export = new MeetingNoteExport(
            [
                Row("=1+1", decision: "Staja başvuracak", alerts: ["Düşük GANO (2026 Güz)", "Düşük GANO (2026 Bahar)"]),
                Row("İkinci görüşme", followUpReason: "GANO düşüşü")
            ],
            [
                new MeetingNoteExportStudent("012345678", "Ali Test", "Dr. Öğr. Üyesi Test A1", 2, Day, true),
                new MeetingNoteExportStudent("220201003", "Can Test", null, 0, null, false)
            ],
            Day.AddDays(-30), Day);

        using var workbook = new XLWorkbook(new MemoryStream(new MeetingNoteExcelWriter().Write(export, new DateTime(2026, 12, 6, 14, 30, 0))));

        var notes = workbook.Worksheet("Görüşmeler");
        Assert.Equal(MeetingNoteExcelWriter.NoteHeaders, notes.Row(1).Cells(1, MeetingNoteExcelWriter.NoteHeaders.Length).Select(c => c.GetString()));
        Assert.Equal(3, notes.RowsUsed().Count());
        var first = notes.Row(2);
        Assert.Equal("012345678", first.Cell(1).GetString());                   // baştaki sıfır korunur
        Assert.Equal(new DateTime(2026, 12, 1), first.Cell(4).GetDateTime());   // tarih türünde
        Assert.Equal("Telefon", first.Cell(5).GetString());
        Assert.Equal("Kariyer", first.Cell(6).GetString());
        Assert.Equal("=1+1", first.Cell(8).GetString());                       // düz metin, formül değil
        Assert.False(first.Cell(8).HasFormula);
        Assert.True(first.Cell(8).Style.Alignment.WrapText);
        Assert.Equal("Staja başvuracak", first.Cell(9).GetString());
        Assert.Equal("Evet", first.Cell(11).GetString());
        Assert.Equal("Düşük GANO (2026 Güz); Düşük GANO (2026 Bahar)", first.Cell(15).GetString());
        Assert.Equal("GANO düşüşü", notes.Row(3).Cell(13).GetString());
        Assert.Equal("Evet", notes.Row(3).Cell(12).GetString());
        Assert.NotNull(notes.AutoFilter);
        Assert.Equal(1, notes.SheetView.SplitRow);

        var summary = workbook.Worksheet("Öğrenci özeti");
        Assert.Equal(MeetingNoteExcelWriter.SummaryHeaders, summary.Row(1).Cells(1, MeetingNoteExcelWriter.SummaryHeaders.Length).Select(c => c.GetString()));
        Assert.Equal(2, summary.Row(2).Cell(4).GetValue<int>());
        Assert.Equal("Dikkat", summary.Row(2).Cell(6).GetString());
        Assert.Equal(0, summary.Row(3).Cell(4).GetValue<int>());              // hiç görüşülmemiş öğrenci de listede
        Assert.True(summary.Row(3).Cell(5).IsEmpty());
        Assert.Equal("Normal", summary.Row(3).Cell(6).GetString());

        var info = workbook.Worksheet("Bilgi");
        Assert.Equal("06.11.2026 – 06.12.2026", info.Cell(2, 2).GetString());
        Assert.Equal(2, info.Cell(3, 2).GetValue<int>());
        Assert.Contains("KVKK", info.Cell(5, 2).GetString());
    }

    [Fact]
    public void Empty_export_still_has_headers()
    {
        using var workbook = new XLWorkbook(new MemoryStream(new MeetingNoteExcelWriter().Write(new MeetingNoteExport([], [], null, null), DateTime.Now)));

        Assert.Single(workbook.Worksheet("Görüşmeler").RowsUsed());
        Assert.Equal("Tümü", workbook.Worksheet("Bilgi").Cell(2, 2).GetString());
    }

    [Theory]
    [InlineData(MeetingType.InPerson, "Yüz yüze")]
    [InlineData(MeetingType.Online, "Çevrim içi")]
    [InlineData(MeetingType.Phone, "Telefon")]
    public void Meeting_types_have_turkish_labels(MeetingType type, string label)
    {
        Assert.Equal(label, MeetingNoteExcelWriter.TypeLabel(type));
    }

    [Fact]
    public void Every_topic_has_a_turkish_label()
    {
        Assert.All(Enum.GetValues<MeetingTopic>(), t => Assert.False(string.IsNullOrWhiteSpace(MeetingNoteExcelWriter.TopicLabel(t))));
        Assert.Equal("Kişisel / motivasyon", MeetingNoteExcelWriter.TopicLabel(MeetingTopic.Personal));
    }

    [Fact]
    public void Other_topic_includes_topic_title_in_excel_column()
    {
        var row = Row("Özel görüşme") with { Topic = MeetingTopic.Other, TopicTitle = "Çift anadal başvurusu" };
        var export = new MeetingNoteExport([row], [new MeetingNoteExportStudent("012345678", "Ali Test", null, 1, Day, false)], null, null);

        using var workbook = new XLWorkbook(new MemoryStream(new MeetingNoteExcelWriter().Write(export, DateTime.Now)));
        Assert.Equal("Diğer: Çift anadal başvurusu", workbook.Worksheet("Görüşmeler").Row(2).Cell(6).GetString());
    }

    private static DateOnly? Parse(string? value) => value is null ? null : DateOnly.Parse(value);

    private static MeetingNoteExportRow Row(string summary, string? decision = null, string? followUpReason = null,
        IReadOnlyList<string>? alerts = null) => new(
        "012345678", "Ali Test", 3, new DateOnly(2026, 12, 1), MeetingType.Phone, MeetingTopic.Career, "Dr. Öğr. Üyesi Test A1",
        summary, decision, null, followUpReason is null, followUpReason is not null, followUpReason, null, alerts ?? []);
}
