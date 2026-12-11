using ClosedXML.Excel;
using OgrenciDanismanlik.Application.MeetingNotes;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Infrastructure.Export;

/// <summary>
/// Görüşmeler Excel dosyası (8.4, ClosedXML). "Görüşmeler" sayfasında her satır bir görüşme notu (önce OBS bilgileri,
/// sonra görüşme); "Öğrenci özeti" sayfasında her filtreli öğrenci, aralıkta görüşülmemişler 0 ile. Biçim öğrenci listesi
/// Excel'iyle aynı: başlık kalın ve dondurulmuş, otomatik filtre açık, tarihler tarih türünde. Metinler her zaman düz
/// metin olarak yazılır; "=" ile başlayan bir not formül olarak çalışmaz.
/// </summary>
public class MeetingNoteExcelWriter : IMeetingNoteExcelWriter
{
    /// <summary>"Görüşmeler" sayfasının başlıkları; sıra satır yazımıyla aynıdır.</summary>
    public static readonly string[] NoteHeaders =
    [
        "Öğrenci no", "Ad soyad", "Sınıf",
        "Görüşme tarihi", "Görüşme türü", "Konu", "Notu yazan", "Özet", "Karar", "Sonraki adım",
        "Öğrenciyle paylaşıldı", "Takip gerekiyor", "Takip nedeni", "Sonraki görüşme", "Ele alınan uyarılar"
    ];

    /// <summary>"Öğrenci özeti" sayfasının başlıkları.</summary>
    public static readonly string[] SummaryHeaders =
    [
        "Öğrenci no", "Ad soyad", "Danışman", "Görüşme sayısı", "Son görüşme", "Takip"
    ];

    private const string DateFormat = "dd.MM.yyyy";

    public byte[] Write(MeetingNoteExport export, DateTime generatedAtLocal)
    {
        using var workbook = new XLWorkbook();

        var notes = workbook.Worksheets.Add("Görüşmeler");
        WriteHeader(notes, NoteHeaders);
        for (var i = 0; i < export.Notes.Count; i++)
        {
            var n = export.Notes[i];
            var row = i + 2;
            var c = 1;
            Text(notes.Cell(row, c++), n.StudentNumber);     // metin: baştaki sıfırlar kaybolmasın
            Text(notes.Cell(row, c++), n.StudentName);
            notes.Cell(row, c++).Value = n.ClassYear;
            Date(notes.Cell(row, c++), n.MeetingDate);
            Text(notes.Cell(row, c++), TypeLabel(n.MeetingType));
            Text(notes.Cell(row, c++), TopicLabel(n.Topic, n.TopicTitle));
            Text(notes.Cell(row, c++), n.AuthorName);
            LongText(notes.Cell(row, c++), n.Summary);
            LongText(notes.Cell(row, c++), n.Decision);
            LongText(notes.Cell(row, c++), n.NextStep);
            Text(notes.Cell(row, c++), YesNo(n.IsSharedWithStudent));
            Text(notes.Cell(row, c++), YesNo(n.RequiresFollowUp));
            LongText(notes.Cell(row, c++), n.FollowUpReason);
            Date(notes.Cell(row, c++), n.NextMeetingDate);
            Text(notes.Cell(row, c), string.Join("; ", n.DiscussedAlerts));
        }
        Finish(notes, NoteHeaders.Length, export.Notes.Count);
        // Uzun metin sütunları sabit genişlikte, satır içinde kayar (AdjustToContents çok geniş yapardı)
        foreach (var column in new[] { 8, 9, 10, 13 })
        {
            notes.Column(column).Width = 50;
        }

        var summary = workbook.Worksheets.Add("Öğrenci özeti");
        WriteHeader(summary, SummaryHeaders);
        for (var i = 0; i < export.Students.Count; i++)
        {
            var s = export.Students[i];
            var row = i + 2;
            Text(summary.Cell(row, 1), s.StudentNumber);
            Text(summary.Cell(row, 2), s.FullName);
            Text(summary.Cell(row, 3), s.AdvisorName ?? "");
            summary.Cell(row, 4).Value = s.MeetingCount;
            Date(summary.Cell(row, 5), s.LastMeetingDate);
            Text(summary.Cell(row, 6), s.RequiresAttention ? "Dikkat" : "Normal");
        }
        Finish(summary, SummaryHeaders.Length, export.Students.Count);

        // Hangi an itibarıyla ve hangi aralıkla alındığı
        var info = workbook.Worksheets.Add("Bilgi");
        info.Cell(1, 1).Value = "Oluşturulma";
        info.Cell(1, 2).Value = generatedAtLocal;
        info.Cell(1, 2).Style.DateFormat.Format = "dd.MM.yyyy HH:mm";
        info.Cell(2, 1).Value = "Tarih aralığı";
        info.Cell(2, 2).Value = RangeText(export.From, export.To);
        info.Cell(3, 1).Value = "Görüşme sayısı";
        info.Cell(3, 2).Value = export.Notes.Count;
        info.Cell(4, 1).Value = "Öğrenci sayısı";
        info.Cell(4, 2).Value = export.Students.Count;
        info.Cell(5, 1).Value = "Not";
        info.Cell(5, 2).Value =
            "Görüşme notlarının metinlerini ve kişisel veri içerir (KVKK). Yalnızca danışmanlık için kullanın; paylaşırken dikkat edin.";
        info.Columns().AdjustToContents();

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    public static string TypeLabel(MeetingType type) => type switch
    {
        MeetingType.InPerson => "Yüz yüze",
        MeetingType.Online => "Çevrim içi",
        _ => "Telefon"
    };

    public static string TopicLabel(MeetingTopic topic, string? topicTitle = null) => topic switch
    {
        MeetingTopic.AcademicStatus => "Akademik durum",
        MeetingTopic.CourseSelection => "Ders seçimi",
        MeetingTopic.Internship => "Staj",
        MeetingTopic.Career => "Kariyer",
        MeetingTopic.Personal => "Kişisel / motivasyon",
        MeetingTopic.Other when !string.IsNullOrWhiteSpace(topicTitle) => $"Diğer: {topicTitle.Trim()}",
        _ => "Diğer"
    };

    private static string RangeText(DateOnly? from, DateOnly? to) => (from, to) switch
    {
        (null, null) => "Tümü",
        ({ } f, null) => $"{f:dd.MM.yyyy} ve sonrası",
        (null, { } t) => $"{t:dd.MM.yyyy} ve öncesi",
        ({ } f, { } t) => $"{f:dd.MM.yyyy} – {t:dd.MM.yyyy}"
    };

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

    /// <summary>Düz metin: değer metin türünde yazılır, "=" ile başlasa da formül olarak yorumlanmaz.</summary>
    private static void Text(IXLCell cell, string? value)
    {
        cell.SetValue(value ?? "");
        cell.Style.NumberFormat.Format = "@";
    }

    private static void LongText(IXLCell cell, string? value)
    {
        Text(cell, value);
        cell.Style.Alignment.WrapText = true;
        cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;
    }

    private static void Date(IXLCell cell, DateOnly? value)
    {
        if (value is { } date)
        {
            cell.Value = date.ToDateTime(TimeOnly.MinValue);
            cell.Style.DateFormat.Format = DateFormat;
        }
    }

    private static string YesNo(bool value) => value ? "Evet" : "Hayır";
}
