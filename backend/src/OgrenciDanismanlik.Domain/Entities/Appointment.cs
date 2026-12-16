using OgrenciDanismanlik.Domain.Common;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Domain.Entities;

/// <summary>
/// Randevu talebi ve randevu (rapor F9, Senaryo 3). Projenin kendi verisidir.
/// Tarih ve saatler uygulamanın saat dilimindeki (Türkiye) duvar saatidir; DateTime yerine DateOnly + TimeOnly kullanılır,
/// çünkü veritabanındaki tüm DateTime alanları UTC olarak yorumlanır.
/// </summary>
public class Appointment : IAuditedEntity
{
    public int Id { get; set; }
    public int StudentId { get; set; }

    /// <summary>Talep anındaki aktif danışman; istemciden alınmaz.</summary>
    public int AdvisorId { get; set; }

    /// <summary>Geçerli randevu günü ve saati (danışman başka saat önerince değişir).</summary>
    public DateOnly Date { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }

    /// <summary>Öğrencinin ilk istediği gün ve saat ("Saat değişti → 23 Eyl" gösterimi için).</summary>
    public DateOnly RequestedDate { get; set; }
    public TimeOnly RequestedStartTime { get; set; }

    public MeetingType MeetingType { get; set; }
    public MeetingTopic Topic { get; set; }

    /// <summary>Konu "Diğer" ise öğrencinin yazdığı kısa başlık (zorunlu); başka konularda boştur (8.1).</summary>
    [AuditMasked]
    public string? TopicTitle { get; set; }

    // Serbest metinler kişisel bilgi içerebilir; audit log'a içerikleri yazılmaz
    [AuditMasked]
    public string? Description { get; set; }

    /// <summary>Danışmanın ret gerekçesi / öneri notu ya da iptal açıklaması.</summary>
    [AuditMasked]
    public string? ResponseNote { get; set; }

    public AppointmentStatus Status { get; set; }

    /// <summary>İptal eden: rol adı (Student, Advisor) ya da "System" (ör. danışman değişti).</summary>
    public string? CancelledByRole { get; set; }

    /// <summary>
    /// Saat değişikliğinden (danışmanın yeni saat önerisi) önceki gün ve saat; öğrencinin zorunlu bilgilendirme
    /// kutusunda "eski saat" olarak gösterilir (Salı revizyonu, madde 3). Değişiklik yoksa boş.
    /// </summary>
    public DateOnly? PreviousDate { get; set; }
    public TimeOnly? PreviousStartTime { get; set; }

    /// <summary>
    /// Öğrencinin danışmanın son yanıtını (onay ya da saat değişikliği) "Okudum, anladım" ile onayladığı an.
    /// Danışman onaylayınca veya yeni saat önerince boşaltılır; boşken öğrenci ekranında kapatılamayan kutu çıkar.
    /// </summary>
    public DateTime? StudentAcknowledgedAt { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? RespondedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    /// <summary>Eşzamanlılık denetimi: aynı anda onay ve iptal gibi işlemlerden yalnızca biri kazanır.</summary>
    public byte[] RowVersion { get; set; } = [];

    public Student Student { get; set; } = null!;
    public Advisor Advisor { get; set; } = null!;
}
