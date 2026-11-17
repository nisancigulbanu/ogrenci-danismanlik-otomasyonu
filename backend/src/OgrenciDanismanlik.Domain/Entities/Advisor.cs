namespace OgrenciDanismanlik.Domain.Entities;

/// <summary>Danışman (akademik personel). Kaynak: OBİS.</summary>
public class Advisor
{
    public int Id { get; set; }

    /// <summary>Sicil / kullanıcı kodu.</summary>
    public required string StaffCode { get; set; }
    public required string Title { get; set; }
    public required string FirstName { get; set; }
    public required string LastName { get; set; }
    public int DepartmentId { get; set; }
    public required string Email { get; set; }

    public bool IsActive { get; set; } = true;
    public DateTime LastSyncedAt { get; set; }

    public Department Department { get; set; } = null!;
    public ICollection<AdvisorAssignment> Assignments { get; set; } = [];
}
