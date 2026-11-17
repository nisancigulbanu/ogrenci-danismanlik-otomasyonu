namespace OgrenciDanismanlik.Domain.Entities;

/// <summary>Öğrencinin bir dönemdeki ortalaması (DNO). Kaynak: OBİS.</summary>
public class StudentTermResult
{
    public int Id { get; set; }
    public int StudentId { get; set; }
    public int TermId { get; set; }
    public decimal TermGpa { get; set; }
    public int EctsEarned { get; set; }

    public Student Student { get; set; } = null!;
    public Term Term { get; set; } = null!;
}
