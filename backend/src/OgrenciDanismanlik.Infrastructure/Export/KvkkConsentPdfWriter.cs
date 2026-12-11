using OgrenciDanismanlik.Application.Auth;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace OgrenciDanismanlik.Infrastructure.Export;

/// <summary>
/// KVKK onam formu / gizlilik taahhüdü PDF'i (9.3): kişi, metin sürümü ve her maddenin son durumu tarihiyle.
/// Islak imza gerekmez; kayıt sistemdeki onay geçmişidir, PDF onun dökümüdür.
/// </summary>
public sealed class KvkkConsentPdfWriter : IKvkkConsentPdfWriter
{
    private static readonly string[] Months = ["Oca", "Şub", "Mar", "Nis", "May", "Haz", "Tem", "Ağu", "Eyl", "Eki", "Kas", "Ara"];
    private const string MutedText = "#5B6670";

    static KvkkConsentPdfWriter()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] Write(ConsentPdfData data) =>
        Document.Create(document => document.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(2, Unit.Centimetre);
            page.DefaultTextStyle(t => t.FontFamily("Lato").FontSize(10.5f));

            page.Header().PaddingBottom(14).Column(column =>
            {
                column.Item().Text("SELÇUK ÜNİVERSİTESİ · Öğrenci Danışmanlık Sistemi").Bold().FontSize(12);
                column.Item().PaddingTop(4).Text(data.RoleLabel == "Öğrenci"
                    ? "Kişisel verilerin işlenmesine ilişkin açık rıza (onam) formu"
                    : "Personel gizlilik taahhüdü").Bold().FontSize(14);
            });

            page.Content().Column(column =>
            {
                column.Spacing(6);
                Row(column, "Ad soyad", data.DisplayName);
                Row(column, "Kurumsal e-posta", data.UserName);
                if (data.StudentNumber is not null) Row(column, "Öğrenci numarası", data.StudentNumber);
                Row(column, "Metin sürümü", data.Version);

                column.Item().PaddingTop(12).Text("Maddeler").Bold().FontSize(12);
                foreach (var item in data.CurrentItems)
                {
                    column.Item().Border(0.5f).BorderColor("#C9D2DA").Padding(8).Column(c =>
                    {
                        c.Item().Text(item.Label);
                        c.Item().PaddingTop(4).Text(text =>
                        {
                            text.Span(item.Granted ? "Onaylandı" : "Geri alındı").Bold();
                            text.Span($" · {Format(item.OccurredAt)} · sürüm {item.Version}").FontColor(MutedText);
                        });
                    });
                }

                if (data.Withdrawn)
                {
                    column.Item().PaddingTop(8).Text("Açık rıza geri alınmıştır; bilgi formu, burs bilgileri ve fotoğraf silinmiştir.").Bold();
                }

                column.Item().PaddingTop(14).Text(
                    "Bu belge Sistem'deki onay kayıtlarının dökümüdür. Rızanızı \"KVKK ve gizlilik\" sayfasından dilediğiniz zaman " +
                    "geri alabilir, KVKK m. 11 kapsamındaki haklarınız için üniversitenin KVKK başvuru adresine başvurabilirsiniz.")
                    .FontColor(MutedText).FontSize(9.5f);
            });

            page.Footer().AlignRight().Text($"Oluşturulma: {Format(data.GeneratedAtLocal)}").FontSize(9).FontColor(MutedText);
        })).GeneratePdf();

    private static void Row(ColumnDescriptor column, string label, string value) =>
        column.Item().Row(row =>
        {
            row.ConstantItem(130).Text(label).FontColor(MutedText);
            row.RelativeItem().Text(value);
        });

    private static string Format(DateTime local) => $"{local.Day} {Months[local.Month - 1]} {local.Year} {local:HH:mm}";
}
