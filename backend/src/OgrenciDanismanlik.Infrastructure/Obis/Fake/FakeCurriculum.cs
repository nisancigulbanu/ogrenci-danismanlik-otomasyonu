namespace OgrenciDanismanlik.Infrastructure.Obis.Fake;

/// <summary>Sahte veri için örnek Bilgisayar Mühendisliği ders planı (8 yarıyıl, her yarıyıl 30 AKTS).</summary>
internal static class FakeCurriculum
{
    public sealed record CurriculumCourse(string Code, string Name, int Credit, int Ects, int Semester);

    public static readonly IReadOnlyList<CurriculumCourse> Courses =
    [
        new("BM101", "Bilgisayar Mühendisliğine Giriş", 3, 5, 1),
        new("MAT101", "Matematik I", 4, 6, 1),
        new("FIZ101", "Fizik I", 4, 6, 1),
        new("BM103", "Programlamaya Giriş", 4, 7, 1),
        new("TDL101", "Türk Dili I", 2, 2, 1),
        new("ING101", "İngilizce I", 2, 4, 1),

        new("MAT102", "Matematik II", 4, 6, 2),
        new("FIZ102", "Fizik II", 4, 6, 2),
        new("BM102", "Nesneye Yönelik Programlama", 4, 7, 2),
        new("BM104", "Ayrık Matematik", 3, 5, 2),
        new("TDL102", "Türk Dili II", 2, 2, 2),
        new("ING102", "İngilizce II", 2, 4, 2),

        new("BM201", "Veri Yapıları", 4, 7, 3),
        new("BM203", "Sayısal Tasarım", 4, 6, 3),
        new("MAT201", "Lineer Cebir", 3, 5, 3),
        new("MAT203", "Diferansiyel Denklemler", 3, 5, 3),
        new("BM205", "Elektrik Devreleri", 3, 5, 3),
        new("AIT201", "Atatürk İlkeleri ve İnkılap Tarihi I", 2, 2, 3),

        new("BM202", "Algoritma Analizi", 4, 7, 4),
        new("BM204", "Bilgisayar Organizasyonu", 4, 6, 4),
        new("MAT202", "Olasılık ve İstatistik", 3, 5, 4),
        new("BM206", "Web Programlama", 3, 5, 4),
        new("BM208", "Sayısal Analiz", 3, 5, 4),
        new("AIT202", "Atatürk İlkeleri ve İnkılap Tarihi II", 2, 2, 4),

        new("BM305", "Veritabanı Yönetim Sistemleri", 4, 6, 5),
        new("BM307", "İşletim Sistemleri", 4, 6, 5),
        new("BM309", "Bilgisayar Ağları", 3, 5, 5),
        new("BM311", "Yazılım Mühendisliği", 3, 5, 5),
        new("BM313", "Mikroişlemciler", 3, 5, 5),
        new("BMS21", "Mobil Programlama (seçmeli)", 3, 3, 5),

        new("BM302", "Biçimsel Diller ve Otomatlar", 3, 5, 6),
        new("BM304", "Yapay Zekâ", 3, 6, 6),
        new("BM306", "Bilgisayar Grafiği", 3, 5, 6),
        new("BM308", "Sistem Programlama", 3, 5, 6),
        new("BM310", "Bilgi Güvenliği", 3, 5, 6),
        new("BMS22", "Bulut Bilişim (seçmeli)", 3, 4, 6),

        new("BM401", "Bitirme Projesi I", 2, 6, 7),
        new("BM403", "Derleyici Tasarımı", 3, 6, 7),
        new("BM405", "Paralel Programlama", 3, 6, 7),
        new("BM407", "Mühendislik Etiği", 2, 3, 7),
        new("BMS41", "Makine Öğrenmesi (seçmeli)", 3, 5, 7),
        new("BMS43", "Görüntü İşleme (seçmeli)", 3, 4, 7),

        new("BM402", "Bitirme Projesi II", 4, 10, 8),
        new("BM404", "Staj", 0, 6, 8),
        new("BM406", "Girişimcilik", 2, 3, 8),
        new("BMS42", "Derin Öğrenme (seçmeli)", 3, 6, 8),
        new("BMS44", "Gömülü Sistemler (seçmeli)", 3, 5, 8),
    ];
}
