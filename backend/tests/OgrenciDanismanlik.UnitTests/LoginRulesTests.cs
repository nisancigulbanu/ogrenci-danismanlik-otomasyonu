using OgrenciDanismanlik.Application.Auth;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.UnitTests;

/// <summary>Giriş kuralları: kurumsal e-posta biçimi, yerel veriden rol hesabı, aktif rol, öğrencinin giriş hakkı.</summary>
public class LoginRulesTests
{
    private const string Staff = "selcuk.edu.tr";
    private const string Student = "ogr.selcuk.edu.tr";

    [Theory]
    [InlineData("ayse.kaya@selcuk.edu.tr", LoginEmailKind.Staff)]
    [InlineData("AYSE.KAYA@Selcuk.Edu.Tr", LoginEmailKind.Staff)]
    [InlineData("  ayse.kaya@selcuk.edu.tr  ", LoginEmailKind.Staff)]
    [InlineData("220201034@ogr.selcuk.edu.tr", LoginEmailKind.Student)]
    [InlineData("ayse.kaya@ogr.selcuk.edu.tr", LoginEmailKind.Invalid)]      // öğrenci adresinde yalnızca numara
    [InlineData("22020103a@ogr.selcuk.edu.tr", LoginEmailKind.Invalid)]
    [InlineData("ayse.kaya@x.selcuk.edu.tr", LoginEmailKind.Invalid)]        // alt alan adı kabul edilmez
    [InlineData("ayse.kaya@selcuk.edu.tr.example.com", LoginEmailKind.Invalid)]
    [InlineData("ayse.kaya@gmail.com", LoginEmailKind.Invalid)]
    [InlineData("ayse.kaya", LoginEmailKind.Invalid)]
    [InlineData("@selcuk.edu.tr", LoginEmailKind.Invalid)]
    [InlineData("a@b@selcuk.edu.tr", LoginEmailKind.Invalid)]
    [InlineData("ayse kaya@selcuk.edu.tr", LoginEmailKind.Invalid)]
    [InlineData("", LoginEmailKind.Invalid)]
    [InlineData(null, LoginEmailKind.Invalid)]
    public void Classifies_institutional_emails(string? email, LoginEmailKind expected) =>
        Assert.Equal(expected, LoginRules.Classify(email, Staff, Student));

    [Theory]
    [InlineData(true, false, false, false, new[] { Roles.Student })]
    [InlineData(false, true, false, false, new[] { Roles.Advisor })]
    [InlineData(false, true, true, false, new[] { Roles.Advisor, Roles.DepartmentAdmin })]   // bölüm başkanı
    [InlineData(false, false, true, false, new string[0])]                                   // danışman değilse başkan olamaz
    [InlineData(false, false, false, true, new[] { Roles.SystemAdmin })]
    [InlineData(false, false, false, false, new string[0])]
    public void Roles_come_from_local_data(bool isStudent, bool isAdvisor, bool isHead, bool isSystemAdmin, string[] expected) =>
        Assert.Equal(expected, LoginRules.ComputeRoles(isStudent, isAdvisor, isHead, isSystemAdmin));

    [Fact]
    public void Active_role_is_the_requested_one_only_if_the_user_has_it()
    {
        IReadOnlyList<string> head = [Roles.Advisor, Roles.DepartmentAdmin];

        Assert.Equal(Roles.Advisor, LoginRules.ResolveActiveRole(head, null));               // varsayılan: danışman görünümü
        Assert.Equal(Roles.DepartmentAdmin, LoginRules.ResolveActiveRole(head, Roles.DepartmentAdmin));
        Assert.Equal(Roles.Advisor, LoginRules.ResolveActiveRole(head, Roles.SystemAdmin));  // sahip olmadığı rol
        Assert.Null(LoginRules.ResolveActiveRole([], Roles.Advisor));
    }

    [Theory]
    [InlineData(StudentStatus.Active, true)]
    [InlineData(StudentStatus.Frozen, true)]
    [InlineData(StudentStatus.Graduated, true)]
    [InlineData(StudentStatus.Erasmus, true)]
    [InlineData(StudentStatus.Farabi, true)]
    [InlineData(StudentStatus.Mevlana, true)]
    [InlineData(StudentStatus.DisciplinarySuspension, true)]
    [InlineData(StudentStatus.Withdrawn, false)]
    [InlineData(StudentStatus.TransferredOut, false)]
    public void Students_who_left_the_department_cannot_log_in(StudentStatus status, bool expected) =>
        Assert.Equal(expected, LoginRules.CanStudentLogIn(status));
}
