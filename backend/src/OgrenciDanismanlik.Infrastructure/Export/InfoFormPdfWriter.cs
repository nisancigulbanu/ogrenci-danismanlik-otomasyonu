using System.Globalization;
using OgrenciDanismanlik.Application.InfoForms;
using OgrenciDanismanlik.Domain.Enums;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace OgrenciDanismanlik.Infrastructure.Export;

/// <summary>
/// Öğrenci bilgi formunu fakültenin basılı formu (TF-ÖİŞL-13) düzeninde PDF'e yazar (6.1).
/// Satırlar, sıraları, büyük harfli etiketler ve işaret kutuları formla aynıdır; sütun oranları formun Word
/// tablolarındaki genişliklerden alındı. A4, 1 cm kenar boşluğu; Word formundaki Calibri yerine paketle gelen Lato
/// (Lato daha geniş olduğu için 9 punto; form tek sayfaya sığar).
/// Boş alanlar boş bırakılır (çıktıya elle yazılabilsin). İmza kutusu her zaman boştur.
/// </summary>
public sealed class InfoFormPdfWriter : IInfoFormPdfWriter
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly Lazy<byte[]> Logo = new(LoadLogo);
    private const float Line = 0.75f;
    private const string Dots = "……………";

    static InfoFormPdfWriter()
    {
        // Ücretsiz Community lisansı (yıllık geliri 1 milyon doları aşmayan kurum/kişi; öğrenci projesi)
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] Write(InfoFormPdfData data) =>
        Document.Create(document => document.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(1, Unit.Centimetre);
            // Lato QuestPDF ile birlikte gelir: PDF her sunucuda aynı görünür (Calibri lisanslıdır, dağıtılamaz)
            page.DefaultTextStyle(t => t.FontFamily("Lato").FontSize(9));
            page.Header().Element(c => Header(c, data));
            // Basılı form tek sayfadır: içerik sığmazsa (ör. uzun adres) orantılı küçültülür, ikinci sayfaya taşmaz
            page.Content().PaddingTop(6).ScaleToFit().Column(column =>
            {
                column.Spacing(5);
                column.Item().Element(c => TitleRow(c, data));
                column.Item().Element(c => StudentTable(c, data));
                column.Item().Element(c => ParentTable(c, "ANNE", data.Fields.Mother));
                column.Item().Element(c => ParentTable(c, "BABA", data.Fields.Father));
                column.Item().Element(c => FamilyTable(c, data));
                column.Item().Element(DeclarationRow);
            });
        }))
        .WithMetadata(new DocumentMetadata { Title = $"{FacultyInfoForm.Title} - {data.StudentNumber}", Creator = "Öğrenci Danışmanlık Sistemi" })
        .GeneratePdf();

    // ---------------- Başlık ----------------

    private static void Header(IContainer container, InfoFormPdfData data) =>
        container.Table(table =>
        {
            table.ColumnsDefinition(c =>
            {
                c.ConstantColumn(70);
                c.RelativeColumn();
                c.ConstantColumn(90);
                c.ConstantColumn(75);
            });
            table.Cell().RowSpan(3).Element(Cell).AlignCenter().AlignMiddle().Height(54).Image(Logo.Value).FitArea();
            table.Cell().RowSpan(3).Element(Cell).AlignCenter().AlignMiddle().Column(c =>
            {
                c.Item().AlignCenter().Text(FacultyInfoForm.University).Bold().FontSize(12);
                c.Item().AlignCenter().Text($"{data.FacultyName.ToUpper(Turkish)} DEKANLIĞI").Bold().FontSize(12);
            });
            foreach (var (label, value) in new[]
                     {
                         ("Doküman No", FacultyInfoForm.DocumentNo),
                         ("Revizyon Tarihi", FacultyInfoForm.RevisionDate),
                     })
            {
                table.Cell().Element(Cell).Text(label).FontSize(8);
                table.Cell().Element(Cell).Text(value).FontSize(8);
            }
            table.Cell().Element(Cell).Text("Sayfa No").FontSize(8);
            table.Cell().Element(Cell).Text(t =>
            {
                t.DefaultTextStyle(x => x.FontSize(8));
                t.CurrentPageNumber();
                t.Span(" / ");
                t.TotalPages();
            });
        });

    private static void TitleRow(IContainer container, InfoFormPdfData data) =>
        container.Table(table =>
        {
            table.ColumnsDefinition(c =>
            {
                c.RelativeColumn(5949);
                c.RelativeColumn(1134);
                c.RelativeColumn(3679);
            });
            table.Cell().Element(Cell).AlignCenter().Text(FacultyInfoForm.Title).Bold().FontSize(11);
            table.Cell().Element(Cell).Text("TARİH").Bold();
            table.Cell().Element(Cell).Text(Date(data.FormDate));
        });

    // ---------------- Öğrenci ----------------

    private static void StudentTable(IContainer container, InfoFormPdfData data)
    {
        var f = data.Fields;
        container.Table(table =>
        {
            table.ColumnsDefinition(c =>
            {
                c.RelativeColumn(2122);
                c.RelativeColumn(2126);
                c.RelativeColumn(1701);
                c.RelativeColumn(2551);
                c.RelativeColumn(2262);
            });

            Label(table, "ADI SOYADI");
            Value(table, data.FullName);
            Label(table, "T.C. KİMLİK NO");
            Value(table, f.NationalId);
            table.Cell().RowSpan(5).Element(Cell).AlignCenter().AlignMiddle().Element(c =>
            {
                if (data.Photo is { } photo)
                {
                    c.Height(96).Image(photo).FitArea();
                }
                else
                {
                    c.Text("FOTO").Bold();
                }
            });

            Label(table, "ÖĞRENCİ NO");
            Value(table, data.StudentNumber);
            Label(table, "KAN GRUBU");
            Value(table, BloodTypeText(f.BloodType));

            Label(table, "BÖLÜMÜ");
            Value(table, data.DepartmentName);
            Label(table, "ÖĞRETİM TÜRÜ");
            table.Cell().Element(Cell).Element(c => Options(c,
                ("N.Ö.", data.EducationType == EducationType.Day),
                ("İ.Ö.", data.EducationType == EducationType.Evening)));

            Label(table, "CEP TEL NO");
            Value(table, f.MobilePhone);
            Label(table, "E-POSTA");
            Value(table, f.PersonalEmail);

            Label(table, "DOĞUM YERİ/ TARİHİ");
            Value(table, JoinNonEmpty(" / ", data.BirthProvinceName, f.BirthDate is { } b ? Date(b) : null));
            Label(table, "UYRUĞU");
            Value(table, f.Nationality);

            WideRow(table, "ADRESİ", c => Options(c,
                ("EV", f.Housing is StudentHousing.WithFamily or StudentHousing.StudentHouse),
                ("KYK YURDU", f.Housing == StudentHousing.KykDormitory),
                ("ÖZEL YURT", f.Housing == StudentHousing.PrivateDormitory),
                ($"DİĞER: {(f.Housing == StudentHousing.Other ? f.HousingOtherDescription : null) ?? Dots}", f.Housing == StudentHousing.Other)));
            WideRow(table, "AİLENİZİN HALEN OTURMAKTA OLDUĞU EV ADRESİ VE TELEFON NUMARASI", c => c.Text(JoinNonEmpty(" — ",
                JoinNonEmpty(", ", f.FamilyAddress, data.FamilyProvinceName),
                f.FamilyPhone is { } phone ? $"Tel: {phone}" : null)));
            WideRow(table, "ÖNCEKİ MEZUN OLDUĞU OKUL", c => c.Text(f.HighSchool ?? ""));
            WideRow(table, "ENGEL DURUMU", c => Options(c,
                ("YOK", f.HasReportedDisability == false),
                (f.HasReportedDisability == true
                    ? $"% {f.DisabilityPercentage} ORANINDA {f.DisabilityDescription ?? Dots} ENGELLİYİM."
                    : $"% {Dots} ORANINDA {Dots} ENGELLİYİM.", f.HasReportedDisability == true)));
            WideRow(table, "KRONİK HASTALIK DURUMU", c => Options(c,
                ("YOK", f.HasChronicCondition == false),
                ($"VAR: {(f.HasChronicCondition == true ? f.ChronicConditionDescription : null) ?? Dots}", f.HasChronicCondition == true)));
            WideRow(table, "ŞEHİT VEYA GAZİ ÇOCUĞU MUSUNUZ?", c => YesNo(c, f.IsMartyrOrVeteranRelative));
            WideRow(table, "YETİŞTİRME YURDUNDA KALDINIZ MI?", c => YesNo(c, f.GrewUpInStateCare));
            WideRow(table, "GENEL AKADEMİK NOT ORTALAMASI (GANO)", c => c.Text(data.Gpa?.ToString("0.00", Turkish) ?? ""));
        });
    }

    // ---------------- Anne / baba ----------------

    private static void ParentTable(IContainer container, string title, ParentInfo? p)
    {
        var alive = p?.IsAlive;
        container.Table(table =>
        {
            table.ColumnsDefinition(c =>
            {
                c.RelativeColumn(1413);
                c.RelativeColumn(2835);
                c.RelativeColumn(2551);
                c.RelativeColumn(1791);
                c.RelativeColumn(2172);
            });
            table.Cell().RowSpan(6).Element(Cell).AlignCenter().AlignMiddle().Text(title).Bold();

            Label(table, "ADI SOYADI");
            table.Cell().ColumnSpan(3).Element(Cell).Text(p?.FullName ?? "");
            Label(table, "CEP TEL NO");
            table.Cell().ColumnSpan(3).Element(Cell).Text(p?.Phone ?? "");

            Label(table, "MESLEĞİ");
            Value(table, p?.Occupation);
            Label(table, "SOSYAL GÜVENCE");
            table.Cell().Element(Cell).Element(c => Options(c, ("VAR", p?.HasSocialSecurity == true), ("YOK", p?.HasSocialSecurity == false)));

            Label(table, "İŞ YERİNİN ADI");
            Value(table, p?.Workplace);
            Label(table, "AYLIK GELİRİ (TL)");
            Value(table, Money(p?.MonthlyIncome));

            Label(table, "ÖĞRENİM DURUMU");
            table.Cell().ColumnSpan(3).Element(Cell).Text(EducationText(p?.Education));

            Label(table, "HAYATTA OLMA DURUMU");
            table.Cell().ColumnSpan(3).Element(Cell).Element(c => Options(c,
                ("SAĞ", alive == true),
                ($"{(alive == false && p?.DeathYear is { } year ? year.ToString(CultureInfo.InvariantCulture) : Dots)} YILINDA VEFAT ETTİ.", alive == false)));
        });
    }

    // ---------------- Aile, kardeş, burs ----------------

    private static void FamilyTable(IContainer container, InfoFormPdfData data)
    {
        var f = data.Fields;
        container.Table(table =>
        {
            table.ColumnsDefinition(c =>
            {
                c.RelativeColumn(4248);
                c.RelativeColumn(5386);
                c.RelativeColumn(1128);
            });

            void Wide(string label, Action<IContainer> value)
            {
                Label(table, label);
                table.Cell().ColumnSpan(2).Element(Cell).Element(value);
            }

            Wide("ANNE-BABA BİRLİKTE Mİ YAŞIYOR?", c => Options(c,
                ("BİRLİKTE", f.ParentsRelationship == ParentsRelationship.Together),
                ("BOŞANMIŞ", f.ParentsRelationship == ParentsRelationship.Divorced),
                ("AYRI", f.ParentsRelationship == ParentsRelationship.Separated)));
            Wide("AİLEDE ENGELLİ BİREY VAR MI?", c => Options(c,
                ("YOK", f.HasDisabledFamilyMember == false),
                ("ANNE", f.DisabledFamilyMemberIsMother == true),
                ("BABA", f.DisabledFamilyMemberIsFather == true),
                ($"KARDEŞ: {(f.DisabledFamilyMemberIsSibling == true ? f.DisabledSiblingDescription : null) ?? ""}".TrimEnd(),
                    f.DisabledFamilyMemberIsSibling == true)));
            Wide("AİLENİZİN ORTALAMA AYLIK GELİRİ (Maaş/ücret, kira, yan gelir, vb.)", c => c.Text(Money(f.HouseholdMonthlyIncome)));
            Wide("AİLENİZİN OTURDUĞU EV", c => Options(c,
                ("KENDİ EVİ", f.FamilyHome == FamilyHome.Owned),
                ("LOJMAN, KİRA ÖDEMEDEN OTURULAN YAKININ EVİ", f.FamilyHome == FamilyHome.RentFree),
                ("KREDİ ÖDEMELİ KENDİ EVİ", f.FamilyHome == FamilyHome.Mortgaged),
                ("KİRA", f.FamilyHome == FamilyHome.Rented)));
            Wide("AİLENİZİN SAHİP OLDUĞU (HİSSELİ YA DA BÜTÜN) İŞARETLEYİNİZ", c => Options(c,
                ("YAZLIK EV", f.OwnsSummerHouse == true),
                ("DÜKKÂN", f.OwnsShop == true),
                ("KİRA GETİREN EV", f.OwnsRentalHouse == true),
                ("ARABA", f.OwnsCar == true)));

            table.Cell().RowSpan(5).Element(Cell).AlignMiddle().Text("KARDEŞ SAYISI").Bold();
            foreach (var (label, value) in new[]
                     {
                         ("Okul Öncesi, İlköğretim ve Ortaokulda Okuyan Kardeş Sayısı", f.SiblingsInPrimarySchool),
                         ("Lise ve Açık Öğretimde Okuyan Kardeş Sayısı", f.SiblingsInHighSchool),
                         ("Üniversite (Kent İçi) Okuyan Kardeş Sayısı", f.SiblingsInUniversityInCity),
                         ("Üniversite (Kent Dışı) Okuyan Kardeş Sayısı", f.SiblingsInUniversityOutOfCity),
                         ("Toplam Kardeş Sayısı", f.SiblingCount),
                     })
            {
                table.Cell().Element(Cell).Text(label).FontSize(8);
                table.Cell().Element(Cell).AlignCenter().Text(value?.ToString(CultureInfo.InvariantCulture) ?? "");
            }

            AmountRow(table, "BURS ALIYOR MUSUNUZ?", data.GrantMonthlyTotal);
            AmountRow(table, "ÖĞRENİM KREDİSİ ALIYOR MUSUNUZ?", data.LoanMonthlyTotal);
            AmountRow(table, "ÇALIŞIYOR MUSUNUZ?",
                f.Employment is null ? null
                : f.Employment == StudentEmployment.None ? 0m
                : f.StudentMonthlyIncome ?? -1m);
        });
    }

    /// <summary>"☐ EVET miktarı belirtiniz: … TL | ☐ HAYIR". amount: null = HAYIR, -1 = evet ama tutar yok, 0 = hayır.</summary>
    private static void AmountRow(TableDescriptor table, string label, decimal? amount)
    {
        var yes = amount is { } a && a != 0;
        var text = amount is > 0 ? Money(amount) : Dots;
        Label(table, label);
        table.Cell().Element(Cell).Element(c => Options(c, ($"EVET miktarı belirtiniz: {text} TL", yes)));
        table.Cell().Element(Cell).Element(c => Options(c, ("HAYIR", !yes)));
    }

    private static void DeclarationRow(IContainer container) =>
        container.Table(table =>
        {
            table.ColumnsDefinition(c =>
            {
                c.RelativeColumn(8642);
                c.RelativeColumn(2120);
            });
            table.Cell().Element(Cell).Height(40).AlignMiddle().Text(FacultyInfoForm.Declaration);
            table.Cell().Element(Cell).Height(40).AlignCenter().Text("İMZA").Bold();
        });

    // ---------------- Yardımcılar ----------------

    private static IContainer Cell(IContainer c) => c.Border(Line).BorderColor(Colors.Black).PaddingVertical(2).PaddingHorizontal(4).AlignMiddle();

    private static void Label(TableDescriptor table, string text) => table.Cell().Element(Cell).Text(text).Bold().FontSize(8);

    private static void Value(TableDescriptor table, string? text) => table.Cell().Element(Cell).Text(text ?? "");

    /// <summary>Etiket + 4 sütunluk değer (öğrenci tablosunda fotoğraf sütunu dahil tüm genişlik).</summary>
    private static void WideRow(TableDescriptor table, string label, Action<IContainer> value)
    {
        Label(table, label);
        table.Cell().ColumnSpan(4).Element(Cell).Element(value);
    }

    private static void YesNo(IContainer c, bool? value) => Options(c, ("EVET", value == true), ("HAYIR", value == false));

    /// <summary>Yan yana işaret kutuları; işaretli olanın kutusunda X vardır (Word formundaki ☐/☒ ile aynı).</summary>
    /// <remarks>
    /// Her seçenek (kutu + yazısı) bölünmez bir parçadır; sığmayan parça bütün olarak alt satıra geçer (Word'deki gibi).
    /// Çok uzun bir yazı (ör. "DİĞER: ..." açıklaması) kendi içinde satır kaydırır.
    /// </remarks>
    private static void Options(IContainer container, params (string Text, bool Checked)[] options) =>
        container.Inlined(inlined =>
        {
            inlined.Spacing(12);
            inlined.VerticalSpacing(2);
            inlined.BaselineMiddle();
            foreach (var (label, isChecked) in options)
            {
                inlined.Item().Text(text =>
                {
                    text.Element(TextInjectedElementAlignment.AboveBaseline).PaddingBottom(-1).Width(8).Height(8).Border(Line)
                        .AlignCenter().AlignMiddle().Text(isChecked ? "X" : "").FontSize(7).Bold().LineHeight(1);
                    text.Span($" {label}");
                });
            }
        });

    private static string Date(DateOnly date) => date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

    private static string Money(decimal? amount) => amount is { } a ? a.ToString("#,##0.##", Turkish) : "";

    private static string JoinNonEmpty(string separator, params string?[] parts) =>
        string.Join(separator, parts.Where(p => !string.IsNullOrWhiteSpace(p)));

    private static string BloodTypeText(BloodType? type) => type switch
    {
        BloodType.APositive => "A Rh+",
        BloodType.ANegative => "A Rh-",
        BloodType.BPositive => "B Rh+",
        BloodType.BNegative => "B Rh-",
        BloodType.AbPositive => "AB Rh+",
        BloodType.AbNegative => "AB Rh-",
        BloodType.ZeroPositive => "0 Rh+",
        BloodType.ZeroNegative => "0 Rh-",
        _ => "",
    };

    private static string EducationText(EducationLevel? level) => level switch
    {
        EducationLevel.None => "Okur-yazar değil / okul bitirmedi",
        EducationLevel.Primary => "İlkokul",
        EducationLevel.Middle => "Ortaokul",
        EducationLevel.HighSchool => "Lise",
        EducationLevel.Associate => "Ön lisans",
        EducationLevel.Bachelor => "Lisans",
        EducationLevel.Postgraduate => "Yüksek lisans / doktora",
        _ => "",
    };

    private static byte[] LoadLogo()
    {
        using var stream = typeof(InfoFormPdfWriter).Assembly.GetManifestResourceStream("OgrenciDanismanlik.Infrastructure.Export.selcuk-logo.png")
            ?? throw new InvalidOperationException("Logo kaynağı bulunamadı.");
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }
}
