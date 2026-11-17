namespace OgrenciDanismanlik.Domain.Entities;

/// <summary>Ders. Kaynak: OBİS.</summary>
public class Course
{
    public int Id { get; set; }
    public required string Code { get; set; }
    public required string Name { get; set; }
    public int Credit { get; set; }
    public int Ects { get; set; }
}
