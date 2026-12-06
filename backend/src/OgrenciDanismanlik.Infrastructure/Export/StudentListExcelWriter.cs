using OgrenciDanismanlik.Application.InfoForms;
using ClosedXML.Excel;
using OgrenciDanismanlik.Application.Students;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Infrastructure.Export;

/// <summary>
/// Filtrelenmiş öğrenci listesinin .xlsx dosyası (5.8, ClosedXML). Sütunlar ekrandaki gibi gruplanır: önce OBİS
/// bilgileri, sonra danışmanlık, sonra bilgi formu ve burs. Sayılar sayı olarak yazılır (Excel'de sıralanıp
/// filtrelenebilsin); evet/hayır alanları Türkçe metin. İlk satır başlık ve dondurulmuş, otomatik filtre açık.
/// </summary>
public class StudentListExcelWriter : IStudentListExcelWriter
{
    private static readonly Dictionary<StudentStatus, string> StatusLabels = new()
    {
        [StudentStatus.Active] = "Aktif",
        [StudentStatus.Frozen] = "Kaydı dondurulmuş",
        [StudentStatus.Graduated] = "Mezun",
        [StudentStatus.Withdrawn] = "Kaydı silinmiş",
        [StudentStatus.Erasmus] = "Erasmus",
        [StudentStatus.Farabi] = "Farabi",
        [StudentStatus.Mevlana] = "Mevlana",
        [StudentStatus.TransferredOut] = "Yatay geçiş",
        [StudentStatus.DisciplinarySuspension] = "Disiplin uzaklaştırması"
    };

    private static readonly Dictionary<BloodType, string> BloodTypeLabels = new()
    {
        [BloodType.APositive] = "A Rh+",
        [BloodType.ANegative] = "A Rh-",
        [BloodType.BPositive] = "B Rh+",
        [BloodType.BNegative] = "B Rh-",
        [BloodType.AbPositive] = "AB Rh+",
        [BloodType.AbNegative] = "AB Rh-",
        [BloodType.ZeroPositive] = "0 Rh+",
        [BloodType.ZeroNegative] = "0 Rh-"
    };

    /// <summary>Sütun başlıkları; sıra satır yazımıyla aynıdır.</summary>
    public static readonly string[] Headers =
    [
        "Öğrenci no", "Ad soyad", "Sınıf", "Öğrenim durumu", "Mezun olabilir", "GANO", "AKTS",
        "Danışman", "Takip", "Son görüşme",
        "Form durumu", "Form doluluğu (%)", "Doğum yeri", "Ailenin ili", "Kan grubu", "Şehit/gazi yakını", "Resmi engel", "Engel oranı (%)",
        "Gayriresmi engel", "Burslar", "Burs puanı", "Yemek bursu ihtiyacı"
    ];

    public byte[] Write(IReadOnlyList<StudentExportRow> rows, DateTime generatedAtLocal)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Öğrenciler");

        for (var c = 0; c < Headers.Length; c++)
        {
            sheet.Cell(1, c + 1).Value = Headers[c];
        }
        var header = sheet.Range(1, 1, 1, Headers.Length);
        header.Style.Font.Bold = true;
        header.Style.Fill.BackgroundColor = XLColor.FromHtml("#E8F0F7");

        for (var i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            var row = i + 2;
            var c = 1;
            sheet.Cell(row, c++).Value = r.StudentNumber;           // metin: baştaki sıfırlar kaybolmasın
            sheet.Cell(row, c++).Value = r.FullName;
            sheet.Cell(row, c++).Value = r.ClassYear;
            sheet.Cell(row, c++).Value = StatusLabels.GetValueOrDefault(r.Status, r.Status.ToString());
            sheet.Cell(row, c++).Value = YesNo(r.CanGraduate);
            SetNumber(sheet.Cell(row, c++), r.Gpa, "0.00");
            sheet.Cell(row, c++).Value = r.TotalEcts;
            sheet.Cell(row, c++).Value = r.AdvisorName ?? "";
            sheet.Cell(row, c++).Value = r.RequiresAttention ? "Dikkat" : "Normal";
            var meeting = sheet.Cell(row, c++);
            if (r.LastMeetingDate is { } date)
            {
                meeting.Value = date.ToDateTime(TimeOnly.MinValue);
                meeting.Style.DateFormat.Format = "dd.MM.yyyy";
            }
            sheet.Cell(row, c++).Value = r.FormStatus switch
            {
                InfoFormStatus.Submitted => "Gönderildi",
                InfoFormStatus.Draft => "Taslak",
                _ => "Açılmadı"
            };
            sheet.Cell(row, c++).Value = r.FormPercent;
            sheet.Cell(row, c++).Value = r.BirthProvince ?? "";
            sheet.Cell(row, c++).Value = r.FamilyProvince ?? "";
            sheet.Cell(row, c++).Value = r.BloodType is { } blood ? BloodTypeLabels[blood] : "";
            sheet.Cell(row, c++).Value = YesNo(r.MartyrOrVeteranRelative);
            sheet.Cell(row, c++).Value = YesNo(r.ReportedDisability);
            SetNumber(sheet.Cell(row, c++), r.DisabilityPercentage, "0");
            sheet.Cell(row, c++).Value = YesNo(r.UnreportedHealthIssue);
            sheet.Cell(row, c++).Value = r.Scholarships;
            SetNumber(sheet.Cell(row, c++), r.ScholarshipScore, "0");
            sheet.Cell(row, c).Value = YesNo(r.NeedsMealScholarship);
        }

        sheet.SheetView.FreezeRows(1);
        if (rows.Count > 0)
        {
            sheet.Range(1, 1, rows.Count + 1, Headers.Length).SetAutoFilter();
        }
        sheet.Columns().AdjustToContents(1, Math.Min(rows.Count + 1, 200));

        // Hangi an itibarıyla alındığı (liste canlı veriden üretilir)
        var info = workbook.Worksheets.Add("Bilgi");
        info.Cell(1, 1).Value = "Oluşturulma";
        info.Cell(1, 2).Value = generatedAtLocal;
        info.Cell(1, 2).Style.DateFormat.Format = "dd.MM.yyyy HH:mm";
        info.Cell(2, 1).Value = "Satır sayısı";
        info.Cell(2, 2).Value = rows.Count;
        info.Cell(3, 1).Value = "Not";
        info.Cell(3, 2).Value = "Kişisel veri içerir (KVKK). Yalnızca danışmanlık ve burs değerlendirmesi için kullanın; paylaşmayın.";
        info.Columns().AdjustToContents();

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static string YesNo(bool? value) => value switch
    {
        true => "Evet",
        false => "Hayır",
        null => ""
    };

    private static void SetNumber(IXLCell cell, decimal? value, string format)
    {
        if (value is { } v)
        {
            cell.Value = v;
            cell.Style.NumberFormat.Format = format;
        }
    }
}
