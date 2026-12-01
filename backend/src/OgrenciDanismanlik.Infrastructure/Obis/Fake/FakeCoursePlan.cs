namespace OgrenciDanismanlik.Infrastructure.Obis.Fake;

/// <summary>
/// Sahte verinin iç ders planı (8 yarıyıl, her yarıyıl 30 AKTS). Yalnızca GANO, dönem ortalaması ve AKTS toplamlarını
/// gerçekçi üretmek için kullanılır; ders listesi ve notlar OBİS verisi olarak dışarı verilmez (5.9: kapsam dışı).
/// </summary>
internal static class FakeCoursePlan
{
    public sealed record PlannedCourse(string Code, int Ects, int Semester);

    public static readonly IReadOnlyList<PlannedCourse> Courses =
    [
        new("BM101", 5, 1),
        new("MAT101", 6, 1),
        new("FIZ101", 6, 1),
        new("BM103", 7, 1),
        new("TDL101", 2, 1),
        new("ING101", 4, 1),

        new("MAT102", 6, 2),
        new("FIZ102", 6, 2),
        new("BM102", 7, 2),
        new("BM104", 5, 2),
        new("TDL102", 2, 2),
        new("ING102", 4, 2),

        new("BM201", 7, 3),
        new("BM203", 6, 3),
        new("MAT201", 5, 3),
        new("MAT203", 5, 3),
        new("BM205", 5, 3),
        new("AIT201", 2, 3),

        new("BM202", 7, 4),
        new("BM204", 6, 4),
        new("MAT202", 5, 4),
        new("BM206", 5, 4),
        new("BM208", 5, 4),
        new("AIT202", 2, 4),

        new("BM305", 6, 5),
        new("BM307", 6, 5),
        new("BM309", 5, 5),
        new("BM311", 5, 5),
        new("BM313", 5, 5),
        new("BMS21", 3, 5),

        new("BM302", 5, 6),
        new("BM304", 6, 6),
        new("BM306", 5, 6),
        new("BM308", 5, 6),
        new("BM310", 5, 6),
        new("BMS22", 4, 6),

        new("BM401", 6, 7),
        new("BM403", 6, 7),
        new("BM405", 6, 7),
        new("BM407", 3, 7),
        new("BMS41", 5, 7),
        new("BMS43", 4, 7),

        new("BM402", 10, 8),
        new("BM404", 6, 8),
        new("BM406", 3, 8),
        new("BMS42", 6, 8),
        new("BMS44", 5, 8),
    ];
}
