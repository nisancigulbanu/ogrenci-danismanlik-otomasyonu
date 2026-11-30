using OgrenciDanismanlik.Domain.Entities;

namespace OgrenciDanismanlik.Application.Scholarships;

/// <summary>Ayar satırı ↔ ayar nesnesi (alan listesi ScholarshipScoringConfig'ten üretildi).</summary>
public static class ScholarshipScoringSettingsMap
{
    public static ScholarshipScoringConfig ToConfig(ScholarshipScoringSettings s) => new()
    {
        NetMinimumWage = s.NetMinimumWage,
        NeedThreshold = s.NeedThreshold,
        PriorityBonus = s.PriorityBonus,
        IncomeBand1Percent = s.IncomeBand1Percent,
        IncomeBand1Points = s.IncomeBand1Points,
        IncomeBand2Percent = s.IncomeBand2Percent,
        IncomeBand2Points = s.IncomeBand2Points,
        IncomeBand3Percent = s.IncomeBand3Percent,
        IncomeBand3Points = s.IncomeBand3Points,
        IncomeBand4Percent = s.IncomeBand4Percent,
        IncomeBand4Points = s.IncomeBand4Points,
        IncomeAbovePoints = s.IncomeAbovePoints,
        IncomeMax = s.IncomeMax,
        BothParentsDeceasedPoints = s.BothParentsDeceasedPoints,
        OneParentDeceasedPoints = s.OneParentDeceasedPoints,
        ParentsSeparatedPoints = s.ParentsSeparatedPoints,
        DisabledFamilyMemberPoints = s.DisabledFamilyMemberPoints,
        FamilyMax = s.FamilyMax,
        FamilyRentPoints = s.FamilyRentPoints,
        PrivateHousingPoints = s.PrivateHousingPoints,
        KykDormitoryPoints = s.KykDormitoryPoints,
        WithFamilyPoints = s.WithFamilyPoints,
        HousingMax = s.HousingMax,
        UniversitySiblingPoints = s.UniversitySiblingPoints,
        UniversitySiblingMax = s.UniversitySiblingMax,
        SchoolSiblingPoints = s.SchoolSiblingPoints,
        SchoolSiblingMax = s.SchoolSiblingMax,
        SiblingsMax = s.SiblingsMax,
        NoIncomePoints = s.NoIncomePoints,
        LoanOnlyPoints = s.LoanOnlyPoints,
        PartTimePoints = s.PartTimePoints,
        GrantPoints = s.GrantPoints,
        FullTimePoints = s.FullTimePoints,
        IncomeStatusMax = s.IncomeStatusMax,
        GpaHighMin = s.GpaHighMin,
        GpaHighPoints = s.GpaHighPoints,
        GpaMidMin = s.GpaMidMin,
        GpaMidPoints = s.GpaMidPoints,
        GpaLowMin = s.GpaLowMin,
        GpaLowPoints = s.GpaLowPoints,
        GpaMax = s.GpaMax,
        RealEstateWarningCount = s.RealEstateWarningCount,
        VehicleWarningCount = s.VehicleWarningCount
    };

    public static void Apply(ScholarshipScoringSettings s, ScholarshipScoringConfig c)
    {
        s.NetMinimumWage = c.NetMinimumWage;
        s.NeedThreshold = c.NeedThreshold;
        s.PriorityBonus = c.PriorityBonus;
        s.IncomeBand1Percent = c.IncomeBand1Percent;
        s.IncomeBand1Points = c.IncomeBand1Points;
        s.IncomeBand2Percent = c.IncomeBand2Percent;
        s.IncomeBand2Points = c.IncomeBand2Points;
        s.IncomeBand3Percent = c.IncomeBand3Percent;
        s.IncomeBand3Points = c.IncomeBand3Points;
        s.IncomeBand4Percent = c.IncomeBand4Percent;
        s.IncomeBand4Points = c.IncomeBand4Points;
        s.IncomeAbovePoints = c.IncomeAbovePoints;
        s.IncomeMax = c.IncomeMax;
        s.BothParentsDeceasedPoints = c.BothParentsDeceasedPoints;
        s.OneParentDeceasedPoints = c.OneParentDeceasedPoints;
        s.ParentsSeparatedPoints = c.ParentsSeparatedPoints;
        s.DisabledFamilyMemberPoints = c.DisabledFamilyMemberPoints;
        s.FamilyMax = c.FamilyMax;
        s.FamilyRentPoints = c.FamilyRentPoints;
        s.PrivateHousingPoints = c.PrivateHousingPoints;
        s.KykDormitoryPoints = c.KykDormitoryPoints;
        s.WithFamilyPoints = c.WithFamilyPoints;
        s.HousingMax = c.HousingMax;
        s.UniversitySiblingPoints = c.UniversitySiblingPoints;
        s.UniversitySiblingMax = c.UniversitySiblingMax;
        s.SchoolSiblingPoints = c.SchoolSiblingPoints;
        s.SchoolSiblingMax = c.SchoolSiblingMax;
        s.SiblingsMax = c.SiblingsMax;
        s.NoIncomePoints = c.NoIncomePoints;
        s.LoanOnlyPoints = c.LoanOnlyPoints;
        s.PartTimePoints = c.PartTimePoints;
        s.GrantPoints = c.GrantPoints;
        s.FullTimePoints = c.FullTimePoints;
        s.IncomeStatusMax = c.IncomeStatusMax;
        s.GpaHighMin = c.GpaHighMin;
        s.GpaHighPoints = c.GpaHighPoints;
        s.GpaMidMin = c.GpaMidMin;
        s.GpaMidPoints = c.GpaMidPoints;
        s.GpaLowMin = c.GpaLowMin;
        s.GpaLowPoints = c.GpaLowPoints;
        s.GpaMax = c.GpaMax;
        s.RealEstateWarningCount = c.RealEstateWarningCount;
        s.VehicleWarningCount = c.VehicleWarningCount;
    }
}
