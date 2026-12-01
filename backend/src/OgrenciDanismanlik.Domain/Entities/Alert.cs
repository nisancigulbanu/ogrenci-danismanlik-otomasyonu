using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Domain.Entities;

/// <summary>
/// OBİS verisinden kurallarla üretilen uyarı (rapor F7, Senaryo 6). Projenin kendi verisidir ama sistem üretir;
/// senkronizasyon gibi toplu oluştuğu için audit log'a tek tek yazılmaz.
/// Anahtar: (öğrenci, tür, dönem). Gösterilen değer (GANO) burada kopyalanmaz, sorguda okunur.
/// Yaşam döngüsü: açık → görüşüldü (bir görüşme notuna bağlı) → kapandı (koşul ortadan kalkınca).
/// </summary>
public class Alert
{
    public int Id { get; set; }
    public int StudentId { get; set; }
    public AlertType Type { get; set; }
    public int TermId { get; set; }

    /// <summary>Uyarının (yeniden) açıldığı zaman (UTC).</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>Danışmanın görüşmede ele aldığı zaman (UTC); not penceresinden işaretlenir.</summary>
    public DateTime? DiscussedAt { get; set; }
    public int? DiscussedInMeetingNoteId { get; set; }

    /// <summary>Koşul ortadan kalkınca sistem kapatır (UTC).</summary>
    public DateTime? ResolvedAt { get; set; }

    public Student Student { get; set; } = null!;
    public Term Term { get; set; } = null!;
    public MeetingNote? DiscussedInMeetingNote { get; set; }
}
