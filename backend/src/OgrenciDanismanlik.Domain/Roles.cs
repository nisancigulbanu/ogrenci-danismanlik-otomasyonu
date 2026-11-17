namespace OgrenciDanismanlik.Domain;

/// <summary>Sistem rolleri (rapor Bölüm 4).</summary>
public static class Roles
{
    public const string Student = "Student";
    public const string Advisor = "Advisor";
    public const string DepartmentAdmin = "DepartmentAdmin";
    public const string SystemAdmin = "SystemAdmin";

    public static readonly IReadOnlyList<string> All = [Student, Advisor, DepartmentAdmin, SystemAdmin];
}
