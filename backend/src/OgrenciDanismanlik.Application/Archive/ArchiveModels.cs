using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Archive;

/// <summary>Arşiv özetinde seçilebilecek dönem.</summary>
public sealed record ArchiveTermOption(
    string AcademicYear,
    TermSeason Season,
    string Label,
    DateOnly StartDate,
    DateOnly EndDate);

/// <summary>
/// Danışmanın geçmişte danışmanı olduğu ama şu an aktif danışmanlığında bulunmayan öğrenci özeti.
/// En az yetki ilkesi gereği yalnızca bu danışmanın kendisinin yazdığı not sayısı döner.
/// </summary>
public sealed record FormerAdviseeArchiveItem(
    int StudentId,
    string StudentNumber,
    string FullName,
    DateOnly AssignedFrom,
    DateOnly AssignedUntil,
    int OwnMeetingNoteCount);

/// <summary>Danışman veya bölüm başkanı için isteğe bağlı dönem/yıl sonu arşiv özeti.</summary>
public sealed record ArchiveSummary(
    IReadOnlyList<ArchiveTermOption> Terms,
    int ActiveStudentCount,
    int MeetingNoteCount,
    int DocumentCount,
    int ClosedUnarchivedCategoryCount,
    IReadOnlyList<FormerAdviseeArchiveItem> FormerStudents);

/// <summary>Kapanmış belge kategorilerinin arşive kaldırılmasının sonucu.</summary>
public sealed record ArchiveCategoryResetResult(int ArchivedCount);

/// <summary>ZIP dosyasına yazılacak tek bir giriş.</summary>
public sealed record ZipArchiveEntryData(string RelativePath, byte[] Content);

/// <summary>Oluşturulan ZIP arşivi.</summary>
public sealed record ArchivePackage(string FileName, byte[] ZipBytes);

/// <summary>Bellekte ZIP dosyası üretir (Infrastructure, System.IO.Compression).</summary>
public interface IZipArchiveWriter
{
    byte[] Write(IReadOnlyList<ZipArchiveEntryData> entries);
}
