using System.Globalization;
using OgrenciDanismanlik.Application.Appointments;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace OgrenciDanismanlik.Infrastructure.Export;

/// <summary>
/// Bölümün döneme göre görüşme saatleri, ilan panosuna asılabilecek PDF tablo (8.5, QuestPDF). A4 yatay; satırlarda
/// danışmanlar, sütunlarda pazartesi–cuma saat aralıkları ve haftalık toplam. Programı girilmemiş danışman da satırda
/// "Girilmedi" ile görünür. Çok danışman varsa tablo sonraki sayfaya geçer, başlık satırı tekrarlanır.
/// </summary>
public sealed class DepartmentAvailabilityPdfWriter : IDepartmentAvailabilityPdfWriter
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly string[] Months = ["Oca", "Şub", "Mar", "Nis", "May", "Haz", "Tem", "Ağu", "Eyl", "Eki", "Kas", "Ara"];
    private const string HeaderFill = "#E8F0F7";
    private const string MutedText = "#5B6670";

    static DepartmentAvailabilityPdfWriter()
    {
        // Ücretsiz Community lisansı (öğrenci projesi; bkz. InfoFormPdfWriter)
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] Write(DepartmentAvailability data, DateTime generatedAtLocal) =>
        Document.Create(document => document.Page(page =>
        {
            page.Size(PageSizes.A4.Landscape());
            page.Margin(1.2f, Unit.Centimetre);
            page.DefaultTextStyle(t => t.FontFamily("Lato").FontSize(10));

            page.Header().PaddingBottom(10).Column(column =>
            {
                column.Item().Text("SELÇUK ÜNİVERSİTESİ").Bold().FontSize(12);
                column.Item().Text($"{data.FacultyName} · {data.DepartmentName}").FontSize(11);
                column.Item().PaddingTop(4).Text($"Danışman görüşme saatleri · {data.TermLabel}").Bold().FontSize(14);
            });

            page.Content().Table(table =>
            {
                table.ColumnsDefinition(c =>
                {
                    c.RelativeColumn(2.6f);
                    foreach (var _ in AvailabilityExportText.WorkDays)
                    {
                        c.RelativeColumn(1.4f);
                    }
                    c.RelativeColumn(1.1f);
                });

                table.Header(header =>
                {
                    header.Cell().Element(HeaderCell).Text("Danışman").Bold();
                    foreach (var day in AvailabilityExportText.WorkDays)
                    {
                        header.Cell().Element(HeaderCell).Text(AvailabilityExportText.DayLabel(day)).Bold();
                    }
                    header.Cell().Element(HeaderCell).Text("Haftalık").Bold();
                });

                foreach (var advisor in data.Advisors)
                {
                    table.Cell().Element(BodyCell).Column(c =>
                    {
                        c.Item().Text(advisor.FullName).SemiBold();
                        c.Item().Text(advisor.Email).FontSize(8).FontColor(MutedText);
                    });
                    foreach (var day in AvailabilityExportText.WorkDays)
                    {
                        var ranges = advisor.Windows.Where(w => w.DayOfWeek == day).Select(AvailabilityExportText.Range).ToList();
                        table.Cell().Element(BodyCell).Text(ranges.Count == 0 ? "—" : string.Join("\n", ranges));
                    }
                    var weekly = advisor.Windows.Count == 0 ? "Girilmedi" : AvailabilityExportText.Duration(advisor.WeeklyMinutes);
                    table.Cell().Element(BodyCell).Text(weekly);
                }
            });

            page.Footer().Row(row =>
            {
                row.RelativeItem().Text(
                        $"{data.Advisors.Count} danışman · {data.MissingCount} programı girilmemiş · " +
                        $"Randevu dilimi {data.SlotMinutes} dk · Oluşturulma: {FormatDate(generatedAtLocal)}")
                    .FontSize(8).FontColor(MutedText);
                row.ConstantItem(70).AlignRight().Text(t =>
                {
                    t.DefaultTextStyle(s => s.FontSize(8).FontColor(MutedText));
                    t.CurrentPageNumber();
                    t.Span(" / ");
                    t.TotalPages();
                });
            });
        }))
        .WithMetadata(new DocumentMetadata
        {
            Title = $"Danışman görüşme saatleri - {data.DepartmentName} - {data.TermLabel}",
            Creator = "Öğrenci Danışmanlık Sistemi"
        })
        .GeneratePdf();

    /// <summary>"7 Ara 2026 14:30" (arayüzdeki tarih biçimi).</summary>
    public static string FormatDate(DateTime value) =>
        $"{value.Day} {Months[value.Month - 1]} {value.Year} {value.ToString("HH:mm", Turkish)}";

    private static IContainer HeaderCell(IContainer container) =>
        container.Border(0.75f).BorderColor(Colors.Grey.Medium).Background(HeaderFill).Padding(5);

    private static IContainer BodyCell(IContainer container) =>
        container.Border(0.75f).BorderColor(Colors.Grey.Medium).Padding(5);
}
