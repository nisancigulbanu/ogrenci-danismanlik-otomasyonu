namespace OgrenciDanismanlik.Application.Curricula;

/// <summary>Müfredattaki ders (ders bilgisi OBİS kataloğundan okunur, kopyalanmaz).</summary>
public sealed record CurriculumCourseItem(int Id, int CourseId, string Code, string Name, int Credit, int Ects, int Semester, bool IsMandatory);

/// <summary>Bölümün müfredatı. Exists=false: henüz girilmedi (ad ve AKTS varsayılanlarla gelir).</summary>
public sealed record CurriculumDetail(bool Exists, string Name, int GraduationEcts, DateTime? UpdatedAt, IReadOnlyList<CurriculumCourseItem> Courses);

public sealed record CurriculumRequest(string Name, int GraduationEcts);

public sealed record CurriculumCourseRequest(int CourseId, int Semester, bool IsMandatory);

public sealed record CurriculumCourseUpdateRequest(int Semester, bool IsMandatory);

/// <summary>OBİS ders kataloğu araması; InCurriculum: bölüm müfredatında zaten var.</summary>
public sealed record CourseSearchItem(int Id, string Code, string Name, int Credit, int Ects, bool InCurriculum);

/// <summary>
/// Öğrencinin müfredata göre durumu (rapor F8). HasCurriculum=false ise bölüm müfredatı henüz girilmemiştir.
/// Missing: geçilmemiş zorunlu derslerin tamamı (yarıyıl sırasıyla).
/// </summary>
public sealed record CurriculumProgress(
    bool HasCurriculum,
    string? CurriculumName,
    int GraduationEcts,
    int TotalEcts,
    int MandatoryCount,
    int MandatoryPassed,
    int CurrentSemester,
    IReadOnlyList<MissingCourse> Missing);
