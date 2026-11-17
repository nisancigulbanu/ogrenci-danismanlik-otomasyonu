namespace OgrenciDanismanlik.Application.Auth;

/// <summary>Access token içindeki claim adları.</summary>
public static class AppClaimTypes
{
    public const string UserId = "sub";
    public const string UserName = "unique_name";
    public const string DisplayName = "name";
    public const string Role = "role";
    public const string StudentId = "student_id";
    public const string AdvisorId = "advisor_id";
    public const string DepartmentId = "department_id";

    /// <summary>"true" ise kullanıcı şifresini değiştirmeden başka işlem yapamaz.</summary>
    public const string PasswordChangeRequired = "pwd_change_required";

    /// <summary>"true" ise kullanıcı KVKK aydınlatma metnini onaylamadan başka işlem yapamaz.</summary>
    public const string KvkkConsentRequired = "kvkk_consent_required";
}
