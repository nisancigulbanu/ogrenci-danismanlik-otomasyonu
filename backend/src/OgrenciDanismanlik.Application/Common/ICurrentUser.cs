namespace OgrenciDanismanlik.Application.Common;

/// <summary>İsteği yapan (giriş yapmış) kullanıcı. Arka plan işlerinde (ör. senkronizasyon) UserId boştur.</summary>
public interface ICurrentUser
{
    string? UserId { get; }
    IReadOnlyList<string> Roles { get; }
    int? StudentId { get; }
    int? AdvisorId { get; }

    /// <summary>Bölüm yetkilisinin sorumlu olduğu bölüm.</summary>
    int? DepartmentId { get; }

    bool IsInRole(string role) => Roles.Contains(role);
}
