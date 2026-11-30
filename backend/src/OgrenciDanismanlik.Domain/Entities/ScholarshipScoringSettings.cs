using OgrenciDanismanlik.Domain.Common;

namespace OgrenciDanismanlik.Domain.Entities;

/// <summary>
/// Bölümün burs (yemek bursu) puanlama ayarları (5.7). Bölüm başına bir satır; kayıt yoksa varsayılanlar kullanılır.
/// Alanların anlamı Application'daki ScholarshipScoringConfig'te açıklanır (bu sınıf onun veritabanı karşılığıdır;
/// alan listesi oradan üretildi). Değişiklikler audit log'a yazılır.
/// </summary>
public class ScholarshipScoringSettings : IAuditedEntity
{
    public int DepartmentId { get; set; }

    public decimal? NetMinimumWage { get; set; }
    public int NeedThreshold { get; set; }
    public int PriorityBonus { get; set; }
    public int IncomeBand1Percent { get; set; }
    public int IncomeBand1Points { get; set; }
    public int IncomeBand2Percent { get; set; }
    public int IncomeBand2Points { get; set; }
    public int IncomeBand3Percent { get; set; }
    public int IncomeBand3Points { get; set; }
    public int IncomeBand4Percent { get; set; }
    public int IncomeBand4Points { get; set; }
    public int IncomeAbovePoints { get; set; }
    public int IncomeMax { get; set; }
    public int BothParentsDeceasedPoints { get; set; }
    public int OneParentDeceasedPoints { get; set; }
    public int ParentsSeparatedPoints { get; set; }
    public int DisabledFamilyMemberPoints { get; set; }
    public int FamilyMax { get; set; }
    public int FamilyRentPoints { get; set; }
    public int PrivateHousingPoints { get; set; }
    public int KykDormitoryPoints { get; set; }
    public int WithFamilyPoints { get; set; }
    public int HousingMax { get; set; }
    public int UniversitySiblingPoints { get; set; }
    public int UniversitySiblingMax { get; set; }
    public int SchoolSiblingPoints { get; set; }
    public int SchoolSiblingMax { get; set; }
    public int SiblingsMax { get; set; }
    public int NoIncomePoints { get; set; }
    public int LoanOnlyPoints { get; set; }
    public int PartTimePoints { get; set; }
    public int GrantPoints { get; set; }
    public int FullTimePoints { get; set; }
    public int IncomeStatusMax { get; set; }
    public decimal GpaHighMin { get; set; }
    public int GpaHighPoints { get; set; }
    public decimal GpaMidMin { get; set; }
    public int GpaMidPoints { get; set; }
    public decimal GpaLowMin { get; set; }
    public int GpaLowPoints { get; set; }
    public int GpaMax { get; set; }
    public int RealEstateWarningCount { get; set; }
    public int VehicleWarningCount { get; set; }

    public DateTime UpdatedAt { get; set; }

    public Department Department { get; set; } = null!;
}
