namespace OgrenciDanismanlik.Domain.Enums;

/// <summary>
/// Belgenin saklanan inceleme durumu (rapor F10). "Yerine yenisi gönderildi" saklanmaz; belgeye bağlı düzeltilmiş
/// sürüm olup olmadığına bakılarak hesaplanır (DocumentRules.EffectiveStatus).
/// </summary>
public enum DocumentStatus
{
    Pending,
    Reviewed,
    CorrectionRequested
}
