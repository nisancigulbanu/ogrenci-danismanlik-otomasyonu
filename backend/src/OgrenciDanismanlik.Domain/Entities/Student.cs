using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Domain.Entities;

/// <summary>
/// Öğrenci. Kaynak: OBİS (salt okunur, yalnızca senkronizasyon günceller).
/// KVKK gereği TC kimlik no, telefon, adres gibi alanlar bilinçli olarak yoktur.
/// </summary>
public class Student
{
    public int Id { get; set; }
    public required string StudentNumber { get; set; }
    public required string FirstName { get; set; }
    public required string LastName { get; set; }
    public int DepartmentId { get; set; }
    public int ClassYear { get; set; }
    public StudentStatus Status { get; set; }
    public required string Email { get; set; }
    public DateOnly EnrolledOn { get; set; }

    /// <summary>Genel not ortalaması (GANO), 0.00–4.00.</summary>
    public decimal? Gpa { get; set; }
    public int TotalEcts { get; set; }

    /// <summary>Bu dönem kayıtlı olduğu derslerin toplam AKTS'si (OBİS toplam olarak verir; ders listesi alınmaz).</summary>
    public int CurrentTermEcts { get; set; }

    /// <summary>I. / II. öğretim.</summary>
    public EducationType EducationType { get; set; }

    /// <summary>OBİS'e göre mezuniyet şartlarını sağlamış ("mezun olabilir"); durumdan bağımsız işarettir.</summary>
    public bool CanGraduate { get; set; }

    /// <summary>Uzaklaştırma veya üzeri disiplin cezası almış (burs ön elemesi için).</summary>
    public bool HasDisciplinaryPenalty { get; set; }

    /// <summary>Normal öğrenim süresini aşmış (burs ön elemesi için).</summary>
    public bool ExceedsNormalDuration { get; set; }

    /// <summary>
    /// OBİS'teki danışmanı (OBİS'te danışman yoksa boş). Yalnızca senkronizasyon günceller.
    /// Elle yapılan atama OBİS'ten farklıysa sistemdeki atama korunur; bu alan "OBİS ile uyuşmayan atamalar"
    /// listesini hesaplamak için kullanılır.
    /// </summary>
    public int? ObisAdvisorId { get; set; }

    /// <summary>OBİS'ten artık gelmeyen kayıtlar silinmez, pasife alınır.</summary>
    public bool IsActive { get; set; } = true;
    public DateTime LastSyncedAt { get; set; }

    public Department Department { get; set; } = null!;
    public Advisor? ObisAdvisor { get; set; }
    public ICollection<StudentTermResult> TermResults { get; set; } = [];
    public ICollection<AdvisorAssignment> AdvisorAssignments { get; set; } = [];
}
