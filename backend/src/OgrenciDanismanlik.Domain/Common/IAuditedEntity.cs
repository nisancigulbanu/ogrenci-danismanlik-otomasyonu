namespace OgrenciDanismanlik.Domain.Common;

/// <summary>
/// İşaretleyici: bu arayüzü uygulayan entity'lerde kullanıcının yaptığı her ekleme/güncelleme/silme
/// otomatik olarak AuditLogs tablosuna yazılır (rapor F14). Projenin kendi verileri için kullanılır;
/// OBİS kaynaklı tablolar yalnızca senkronizasyonla değiştiği için işaretlenmez.
/// </summary>
public interface IAuditedEntity;
