namespace OgrenciDanismanlik.Domain.Entities;

/// <summary>Bölüm. Kaynak: OBİS.</summary>
public class Department
{
    public int Id { get; set; }
    public required string Code { get; set; }
    public required string Name { get; set; }
    public required string FacultyName { get; set; }

    public ICollection<Student> Students { get; set; } = [];
    public ICollection<Advisor> Advisors { get; set; } = [];
}
