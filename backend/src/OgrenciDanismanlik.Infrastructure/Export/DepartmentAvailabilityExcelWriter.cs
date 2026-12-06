using ClosedXML.Excel;
using OgrenciDanismanlik.Application.Appointments;

namespace OgrenciDanismanlik.Infrastructure.Export;

/// <summary>
/// Bölümün döneme göre görüşme saatleri Excel dosyası (8.5, ClosedXML). "Görüşme saatleri" sayfasında her satır bir
/// danışmanın bir haftalık aralığı; "Danışman özeti" sayfasında her aktif danışman, programı girilmemişler "Girilmedi"
/// ile; "Bilgi" sayfasında bölüm, dönem ve oluşturulma anı. Biçim diğer Excel çıktılarıyla aynı: başlık kalın ve
/// dondurulmuş, otomatik filtre açık; metinler düz metin olarak yazılır.
/// </summary>
public class DepartmentAvailabilityExcelWriter : IDepartmentAvailabilityExcelWriter
{
    public static readonly string[] WindowHeaders = ["Danışman", "E-posta", "Gün", "Başlangıç", "Bitiş", "Süre"];

    public static readonly string[] SummaryHeaders = ["Danışman", "E-posta", "Haftalık toplam", "Aralık sayısı", "Durum"];

    private const string DurationFormat = "[h]:mm";

    public byte[] Write(DepartmentAvailability data, DateTime generatedAtLocal)
    {
        using var workbook = new XLWorkbook();

        var windows = workbook.Worksheets.Add("Görüşme saatleri");
        WriteHeader(windows, WindowHeaders);
        var row = 2;
        foreach (var advisor in data.Advisors)
        {
            foreach (var w in advisor.Windows)
            {
                Text(windows.Cell(row, 1), advisor.FullName);
                Text(windows.Cell(row, 2), advisor.Email);
                Text(windows.Cell(row, 3), AvailabilityExportText.DayLabel(w.DayOfWeek));
                Text(windows.Cell(row, 4), w.StartTime.ToString("HH:mm"));
                Text(windows.Cell(row, 5), w.EndTime.ToString("HH:mm"));
                Duration(windows.Cell(row, 6), (int)(w.EndTime - w.StartTime).TotalMinutes);
                row++;
            }
        }
        Finish(windows, WindowHeaders.Length, row - 2);

        var summary = workbook.Worksheets.Add("Danışman özeti");
        WriteHeader(summary, SummaryHeaders);
        for (var i = 0; i < data.Advisors.Count; i++)
        {
            var a = data.Advisors[i];
            var r = i + 2;
            Text(summary.Cell(r, 1), a.FullName);
            Text(summary.Cell(r, 2), a.Email);
            Duration(summary.Cell(r, 3), a.WeeklyMinutes);
            summary.Cell(r, 4).Value = a.Windows.Count;
            Text(summary.Cell(r, 5), a.Windows.Count == 0 ? "Girilmedi" : "Girildi");
        }
        Finish(summary, SummaryHeaders.Length, data.Advisors.Count);

        var info = workbook.Worksheets.Add("Bilgi");
        var lines = new (string Label, XLCellValue Value)[]
        {
            ("Bölüm", data.DepartmentName),
            ("Fakülte", data.FacultyName),
            ("Dönem", data.TermLabel),
            ("Randevu dilimi", $"{data.SlotMinutes} dakika"),
            ("Danışman sayısı", data.Advisors.Count),
            ("Programı girilmemiş", data.MissingCount),
            ("Oluşturulma", generatedAtLocal)
        };
        for (var i = 0; i < lines.Length; i++)
        {
            info.Cell(i + 1, 1).Value = lines[i].Label;
            info.Cell(i + 1, 2).Value = lines[i].Value;
        }
        info.Cell(lines.Length, 2).Style.DateFormat.Format = "dd.MM.yyyy HH:mm";
        info.Cell(lines.Length + 1, 1).Value = "Not";
        info.Cell(lines.Length + 1, 2).Value =
            "Saatler danışmanların bu dönem için girdiği haftalık görüşme saatleridir; öğrenciler randevuyu bu saatlerden alır.";
        info.Columns().AdjustToContents();

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static void WriteHeader(IXLWorksheet sheet, string[] headers)
    {
        for (var c = 0; c < headers.Length; c++)
        {
            sheet.Cell(1, c + 1).Value = headers[c];
        }
        var header = sheet.Range(1, 1, 1, headers.Length);
        header.Style.Font.Bold = true;
        header.Style.Fill.BackgroundColor = XLColor.FromHtml("#E8F0F7");
    }

    private static void Finish(IXLWorksheet sheet, int columns, int rows)
    {
        sheet.SheetView.FreezeRows(1);
        if (rows > 0)
        {
            sheet.Range(1, 1, rows + 1, columns).SetAutoFilter();
        }
        sheet.Columns().AdjustToContents(1, Math.Min(rows + 1, 200));
    }

    private static void Text(IXLCell cell, string value)
    {
        cell.SetValue(value);
        cell.Style.NumberFormat.Format = "@";
    }

    /// <summary>Süre, Excel'de toplanabilen saat türünde (ör. 1:20).</summary>
    private static void Duration(IXLCell cell, int minutes)
    {
        cell.Value = TimeSpan.FromMinutes(minutes);
        cell.Style.NumberFormat.Format = DurationFormat;
    }
}

/// <summary>Görüşme saatleri çıktılarının ortak metinleri (Excel ve PDF).</summary>
public static class AvailabilityExportText
{
    public static readonly DayOfWeek[] WorkDays =
        [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday];

    public static string DayLabel(DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => "Pazartesi",
        DayOfWeek.Tuesday => "Salı",
        DayOfWeek.Wednesday => "Çarşamba",
        DayOfWeek.Thursday => "Perşembe",
        DayOfWeek.Friday => "Cuma",
        DayOfWeek.Saturday => "Cumartesi",
        _ => "Pazar"
    };

    /// <summary>"10:00–11:00".</summary>
    public static string Range(AvailabilityWindow w) => $"{w.StartTime:HH\\:mm}–{w.EndTime:HH\\:mm}";

    /// <summary>"1 sa 20 dk", "45 dk", "3 sa".</summary>
    public static string Duration(int minutes) => (minutes / 60, minutes % 60) switch
    {
        (0, var m) => $"{m} dk",
        (var h, 0) => $"{h} sa",
        var (h, m) => $"{h} sa {m} dk"
    };
}
