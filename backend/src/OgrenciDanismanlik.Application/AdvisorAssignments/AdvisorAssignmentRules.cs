using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.AdvisorAssignments;

/// <summary>
/// Danışman ataması kuralları. Atamalar yalnızca OBİS'ten gelir (6.2); bu kurallar senkronizasyonda ve atama listesinde
/// kullanılır. Veritabanına ve saate bağımlı değildir; birim testiyle doğrudan sınanır.
/// </summary>
public static class AdvisorAssignmentRules
{
    /// <summary>
    /// Öğrencinin bölümle kaydı sürüyor mu (aktif danışman ataması olabilecek durumlar)? Mezun, kaydı silinmiş veya
    /// yatay geçişle ayrılmış öğrencinin ataması senkronizasyonda kapatılır. Kaydını donduran, değişim programında
    /// (Erasmus/Farabi/Mevlana) olan veya uzaklaştırma cezası alan öğrenci hâlâ bölümün öğrencisidir.
    /// </summary>
    public static bool IsEnrolledStatus(StudentStatus status) =>
        status is StudentStatus.Active or StudentStatus.Frozen or StudentStatus.Erasmus or StudentStatus.Farabi
            or StudentStatus.Mevlana or StudentStatus.DisciplinarySuspension;
}
