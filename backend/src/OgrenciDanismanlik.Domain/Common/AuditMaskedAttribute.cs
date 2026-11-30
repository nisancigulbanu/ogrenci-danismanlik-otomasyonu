namespace OgrenciDanismanlik.Domain.Common;

/// <summary>
/// Bu alanın DEĞERİ audit log'a yazılmaz; yalnızca alanın doldurulduğu/değiştiği bilgisi yazılır.
/// Serbest metin alanları (görüşme özeti gibi) için kullanılır: kişisel veri log tablosuna kopyalanmaz (KVKK, normalize şema).
/// Sınıfa uygulanırsa sınıfın tüm alanları maskelenir (ör. öğrenci bilgi formu).
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Class)]
public sealed class AuditMaskedAttribute : Attribute;
