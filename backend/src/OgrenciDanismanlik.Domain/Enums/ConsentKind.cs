namespace OgrenciDanismanlik.Domain.Enums;

/// <summary>KVKK onay maddesi (9.3). Veritabanında ad olarak saklanır (en fazla 40 karakter).</summary>
public enum ConsentKind
{
    /// <summary>Aydınlatma metnini okudum (herkes). Aydınlatma bir rıza değildir; okunduğunun kaydıdır.</summary>
    NoticeRead,

    /// <summary>Öğrenci: verilerimin aktif danışmanım ve bölüm başkanı tarafından görülmesi ve danışmanlıkta kullanılması.</summary>
    AdvisorAccess,

    /// <summary>Öğrenci: bilgi formundaki sağlık ve özel durum bilgileri (özel nitelikli kişisel veri).</summary>
    SpecialCategoryData,

    /// <summary>Öğrenci: aile, gelir ve barınma bilgilerinin burs değerlendirmesinde kullanılması.</summary>
    Scholarship,

    /// <summary>Personel (danışman, bölüm başkanı, sistem yöneticisi): gizlilik taahhüdü.</summary>
    StaffConfidentiality
}
