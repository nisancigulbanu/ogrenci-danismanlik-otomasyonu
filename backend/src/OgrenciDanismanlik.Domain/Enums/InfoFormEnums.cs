namespace OgrenciDanismanlik.Domain.Enums;

// Öğrenci bilgi formundaki (5.4) seçenekli alanlar. Veritabanında ad olarak (metin) saklanır.

public enum Gender
{
    Female,
    Male
}

public enum MaritalStatus
{
    Single,
    Married
}

public enum BloodType
{
    APositive,
    ANegative,
    BPositive,
    BNegative,
    AbPositive,
    AbNegative,
    ZeroPositive,
    ZeroNegative
}

/// <summary>Öğrencinin şu an kaldığı yer (burs puanlaması C kategorisi).</summary>
public enum StudentHousing
{
    WithFamily,
    KykDormitory,
    PrivateDormitory,
    StudentHouse,
    Other
}

/// <summary>Anne-babanın birlikteliği (ikisi de hayattayken sorulur).</summary>
public enum ParentsRelationship
{
    Together,
    Divorced,
    Separated
}

/// <summary>Ailenin oturduğu ev.</summary>
public enum FamilyHome
{
    Owned,
    Rented,
    RentFree,
    Mortgaged
}

public enum EducationLevel
{
    None,
    Primary,
    Middle,
    HighSchool,
    Associate,
    Bachelor,
    Postgraduate
}

public enum EmploymentStatus
{
    Working,
    NotWorking,
    Retired
}

/// <summary>Öğrencinin çalışma durumu (burs puanlaması E kategorisi).</summary>
public enum StudentEmployment
{
    None,
    PartTime,
    FullTimeInsured
}
