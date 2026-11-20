using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Common;

/// <summary>appsettings.json içindeki "Academic" bölümü.</summary>
public class AcademicOptions
{
    public const string SectionName = "Academic";

    /// <summary>Mezuniyet için gereken toplam AKTS. 2.4'te müfredattan hesaplanacak.</summary>
    public int GraduationEcts { get; set; } = 240;

    public const string DefaultTimeZoneId = "Europe/Istanbul";

    /// <summary>"Bugün" ve randevu saatlerinin hesaplandığı saat dilimi (IANA kimliği). Sunucunun saat diliminden bağımsızdır.</summary>
    public string TimeZoneId { get; set; } = DefaultTimeZoneId;
}

public static class TermLabels
{
    /// <summary>"2025-2026" + Güz → "2025 Güz", Bahar → "2026 Bahar" (tasarımdaki gösterim).</summary>
    public static string Format(string academicYear, TermSeason season)
    {
        var startYear = int.Parse(academicYear[..4]);
        return season switch
        {
            TermSeason.Fall => $"{startYear} Güz",
            TermSeason.Spring => $"{startYear + 1} Bahar",
            _ => $"{startYear + 1} Yaz"
        };
    }

    /// <summary>"2026-2027" + Güz → "2026–2027 Güz" (üst bardaki dönem rozeti).</summary>
    public static string FormatAcademic(string academicYear, TermSeason season)
    {
        var name = season switch
        {
            TermSeason.Fall => "Güz",
            TermSeason.Spring => "Bahar",
            _ => "Yaz"
        };
        return $"{academicYear.Replace('-', '–')} {name}";
    }
}
