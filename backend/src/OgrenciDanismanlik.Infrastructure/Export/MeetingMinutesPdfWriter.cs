using System.Globalization;
using OgrenciDanismanlik.Application.MeetingNotes;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace OgrenciDanismanlik.Infrastructure.Export;

/// <summary>
/// Akademik danışmanlık görüşme tutanağı (Salı revizyonu, madde 4; QuestPDF). A4 dikey, okul logolu başlık; öğrenci ve
/// görüşme bilgileri, görüşme özeti, alınan karar, sonraki adım, takip bilgisi ve imza alanları. Birden fazla görüşme
/// varsa her biri yeni sayfada başlar (toplu indirme).
/// </summary>
public sealed class MeetingMinutesPdfWriter : IMeetingMinutesPdfWriter
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly string[] Months = ["Oca", "Şub", "Mar", "Nis", "May", "Haz", "Tem", "Ağu", "Eyl", "Eki", "Kas", "Ara"];
    private static readonly Lazy<byte[]> Logo = new(LoadLogo);
    private const string Navy = "#13314D";
    private const string LabelFill = "#E8F0F7";
    private const string MutedText = "#5B6670";
    private const string Border = "#B8C4CF";

    static MeetingMinutesPdfWriter()
    {
        // Ücretsiz Community lisansı (öğrenci projesi; bkz. InfoFormPdfWriter)
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] Write(MeetingMinutes minutes, DateTime generatedAtLocal) =>
        Document.Create(document =>
        {
            foreach (var note in minutes.Notes)
            {
                document.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.Margin(1.5f, Unit.Centimetre);
                    page.DefaultTextStyle(t => t.FontFamily("Lato").FontSize(10));

                    page.Header().Element(c => Header(c, minutes));
                    page.Content().PaddingTop(12).Column(column =>
                    {
                        column.Spacing(12);
                        column.Item().Element(c => InfoTable(c, minutes, note));
                        column.Item().Element(c => Section(c, "Görüşme özeti", note.Summary));
                        if (note.Decision is { Length: > 0 } decision)
                        {
                            column.Item().Element(c => Section(c, "Alınan karar", decision));
                        }
                        if (note.NextStep is { Length: > 0 } nextStep)
                        {
                            column.Item().Element(c => Section(c, "Sonraki adım", nextStep));
                        }
                        if (note.RequiresFollowUp || note.NextMeetingDate is not null)
                        {
                            var followUp = string.Join(" · ", new[]
                            {
                                note.RequiresFollowUp ? $"Takip gerekiyor{(note.FollowUpReason is { Length: > 0 } r ? $": {r}" : "")}" : null,
                                note.NextMeetingDate is { } next ? $"Sonraki görüşme: {FormatDate(next)}" : null
                            }.Where(x => x is not null));
                            column.Item().Element(c => Section(c, "Takip", followUp));
                        }
                        if (note.DiscussedAlerts.Count > 0)
                        {
                            column.Item().Element(c => Section(c, "Görüşülen uyarılar", string.Join(", ", note.DiscussedAlerts)));
                        }
                        column.Item().PaddingTop(24).Element(c => Signatures(c, minutes, note));
                    });
                    page.Footer().Row(row =>
                    {
                        row.RelativeItem().Text($"Öğrenci Danışmanlık Sistemi · Oluşturulma: {FormatDateTime(generatedAtLocal)} · Kişisel veri içerir (KVKK)")
                            .FontSize(8).FontColor(MutedText);
                        row.ConstantItem(60).AlignRight().Text(t =>
                        {
                            t.DefaultTextStyle(s => s.FontSize(8).FontColor(MutedText));
                            t.CurrentPageNumber();
                            t.Span(" / ");
                            t.TotalPages();
                        });
                    });
                });
            }
        })
        .WithMetadata(new DocumentMetadata
        {
            Title = $"Görüşme tutanağı - {minutes.StudentNumber}",
            Creator = "Öğrenci Danışmanlık Sistemi"
        })
        .GeneratePdf();

    private static void Header(IContainer container, MeetingMinutes minutes) =>
        container.BorderBottom(1.5f).BorderColor(Navy).PaddingBottom(8).Row(row =>
        {
            row.ConstantItem(56).Height(56).Image(Logo.Value).FitArea();
            row.RelativeItem().PaddingLeft(12).AlignMiddle().Column(c =>
            {
                c.Item().Text("T.C. SELÇUK ÜNİVERSİTESİ").Bold().FontSize(12).FontColor(Navy);
                c.Item().Text($"{minutes.FacultyName} · {minutes.DepartmentName}").FontSize(10);
                c.Item().PaddingTop(2).Text("AKADEMİK DANIŞMANLIK GÖRÜŞME TUTANAĞI").Bold().FontSize(13).FontColor(Navy);
            });
        });

    private static void InfoTable(IContainer container, MeetingMinutes minutes, MeetingMinutesNote note) =>
        container.Table(table =>
        {
            table.ColumnsDefinition(c =>
            {
                c.ConstantColumn(95);
                c.RelativeColumn();
                c.ConstantColumn(95);
                c.RelativeColumn();
            });
            void Pair(string label, string value)
            {
                table.Cell().Element(LabelCell).Text(label).SemiBold();
                table.Cell().Element(ValueCell).Text(value);
            }
            Pair("Öğrenci", minutes.StudentName);
            Pair("Öğrenci no", minutes.StudentNumber);
            Pair("Sınıf", $"{minutes.ClassYear}. sınıf");
            Pair("Danışman", note.AuthorName);
            Pair("Görüşme tarihi", FormatDate(note.MeetingDate));
            Pair("Görüşme şekli", MeetingNoteExcelWriter.TypeLabel(note.MeetingType));
            table.Cell().Element(LabelCell).Text("Konu").SemiBold();
            table.Cell().ColumnSpan(3).Element(ValueCell).Text(MeetingNoteExcelWriter.TopicLabel(note.Topic, note.TopicTitle));
        });

    private static void Section(IContainer container, string title, string text) =>
        container.Column(c =>
        {
            c.Item().Text(title).Bold().FontSize(11).FontColor(Navy);
            c.Item().PaddingTop(4).Border(0.75f).BorderColor(Border).Padding(8).Text(text).LineHeight(1.3f);
        });

    private static void Signatures(IContainer container, MeetingMinutes minutes, MeetingMinutesNote note) =>
        container.Row(row =>
        {
            void Box(string role, string name) => row.RelativeItem().Column(c =>
            {
                c.Item().Text(role).SemiBold();
                c.Item().Text(name).FontColor(MutedText);
                c.Item().PaddingTop(36).LineHorizontal(0.75f).LineColor(Border);
                c.Item().Text("İmza").FontSize(8).FontColor(MutedText);
            });
            Box("Danışman", note.AuthorName);
            row.ConstantItem(40);
            Box("Öğrenci", minutes.StudentName);
        });

    private static IContainer LabelCell(IContainer container) =>
        container.Border(0.75f).BorderColor(Border).Background(LabelFill).Padding(5);

    private static IContainer ValueCell(IContainer container) =>
        container.Border(0.75f).BorderColor(Border).Padding(5);

    /// <summary>"14 Eki 2026" (arayüzdeki tarih biçimi).</summary>
    private static string FormatDate(DateOnly value) => $"{value.Day} {Months[value.Month - 1]} {value.Year}";

    private static string FormatDateTime(DateTime value) =>
        $"{value.Day} {Months[value.Month - 1]} {value.Year} {value.ToString("HH:mm", Turkish)}";

    private static byte[] LoadLogo()
    {
        using var stream = typeof(MeetingMinutesPdfWriter).Assembly.GetManifestResourceStream("OgrenciDanismanlik.Infrastructure.Export.selcuk-logo.png")
            ?? throw new InvalidOperationException("Logo kaynağı bulunamadı.");
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }
}
