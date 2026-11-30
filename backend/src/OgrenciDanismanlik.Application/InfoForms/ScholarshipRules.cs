using System.Globalization;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.InfoForms;

/// <summary>Burs satırı kuralları (5.5).</summary>
public static class ScholarshipRules
{
    /// <summary>Mesajlardaki sayılar sunucunun dil ayarından bağımsız olarak Türkçe biçimlenir (1.000.000).</summary>
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    public const int InstitutionNameMaxLength = 200;

    /// <summary>Öğrenci başına en fazla satır (yazım/tekrar hatalarına karşı makul sınır).</summary>
    public const int MaxRows = 10;

    public const decimal MaxMonthlyAmount = 1_000_000m;

    public const string KykScholarshipName = "KYK Bursu";
    public const string KykLoanName = "KYK Öğrenim Kredisi";

    public const string KykConflictMessage = "KYK Bursu ve KYK Öğrenim Kredisi aynı anda seçilemez.";

    public static bool IsKyk(ScholarshipType type) => type is ScholarshipType.KykScholarship or ScholarshipType.KykLoan;

    /// <summary>Satırın kendi alanları (veritabanına bakmadan). Hatalar alan bazında.</summary>
    public static Dictionary<string, string> Validate(ScholarshipRequest request)
    {
        var errors = new Dictionary<string, string>();
        if (request.Type is not { } type || !Enum.IsDefined(type))
        {
            errors["type"] = "Burs türünü seçin.";
        }
        else if (type == ScholarshipType.Other)
        {
            var name = request.InstitutionName?.Trim();
            if (string.IsNullOrEmpty(name))
            {
                errors["institutionName"] = "Kurum adı zorunludur.";
            }
            else if (name.Length > InstitutionNameMaxLength)
            {
                errors["institutionName"] = $"Kurum adı en fazla {InstitutionNameMaxLength} karakter olabilir.";
            }
            if (request.IsRepayable is null)
            {
                errors["isRepayable"] = "Burs mu kredi mi olduğunu seçin.";
            }
        }
        if (request.MonthlyAmount is null)
        {
            errors["monthlyAmount"] = "Aylık tutar zorunludur.";
        }
        else if (request.MonthlyAmount is <= 0 or > MaxMonthlyAmount)
        {
            errors["monthlyAmount"] = $"Aylık tutar 0'dan büyük ve en fazla {MaxMonthlyAmount.ToString("N0", Turkish)} TL olmalıdır.";
        }
        return errors;
    }

    /// <summary>Doğrulanmış istekten satır. KYK'nın adı ve geri ödeme bilgisi türden gelir.</summary>
    public static StudentScholarship Create(int studentId, ScholarshipRequest request, DateTime now)
    {
        var type = request.Type!.Value;
        return new StudentScholarship
        {
            StudentId = studentId,
            Type = type,
            InstitutionName = type == ScholarshipType.Other ? request.InstitutionName!.Trim() : null,
            MonthlyAmount = request.MonthlyAmount!.Value,
            IsRepayable = type switch
            {
                ScholarshipType.KykLoan => true,
                ScholarshipType.KykScholarship => false,
                _ => request.IsRepayable!.Value
            },
            CreatedAt = now
        };
    }

    public static ScholarshipItem ToItem(StudentScholarship s) => new(
        s.Id,
        s.Type,
        s.Type switch
        {
            ScholarshipType.KykScholarship => KykScholarshipName,
            ScholarshipType.KykLoan => KykLoanName,
            _ => s.InstitutionName ?? ""
        },
        s.MonthlyAmount,
        s.IsRepayable);
}
