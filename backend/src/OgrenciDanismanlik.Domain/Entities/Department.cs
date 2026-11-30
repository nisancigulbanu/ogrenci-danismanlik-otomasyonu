namespace OgrenciDanismanlik.Domain.Entities;

/// <summary>Bölüm. Kaynak: OBİS.</summary>
public class Department
{
    public int Id { get; set; }

    /// <summary>OBİS bölüm kodu: 6 haneli (ör. 331100).</summary>
    public required string Code { get; set; }
    public required string Name { get; set; }
    public required string FacultyName { get; set; }

    /// <summary>Bölüm başkanı: OBİS'ten gelen, bu bölümdeki bir danışman (OBİS'te tanımlı değilse boş).</summary>
    public int? HeadAdvisorId { get; set; }

    public Advisor? HeadAdvisor { get; set; }
    public ICollection<Student> Students { get; set; } = [];
    public ICollection<Advisor> Advisors { get; set; } = [];
}
