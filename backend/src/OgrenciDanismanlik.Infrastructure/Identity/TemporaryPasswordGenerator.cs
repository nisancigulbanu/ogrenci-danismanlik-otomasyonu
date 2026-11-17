using System.Security.Cryptography;

namespace OgrenciDanismanlik.Infrastructure.Identity;

/// <summary>
/// Yöneticinin şifre sıfırlamasında kullanılan geçici şifreyi üretir. Şifre kurallarını (büyük/küçük harf, rakam) sağlar;
/// karıştırılabilecek karakterler (0/O, 1/l/I) kullanılmaz çünkü şifre kullanıcıya sözlü/yazılı iletilebilir.
/// </summary>
public static class TemporaryPasswordGenerator
{
    private const string Upper = "ABCDEFGHJKLMNPQRSTUVWXYZ";
    private const string Lower = "abcdefghijkmnopqrstuvwxyz";
    private const string Digits = "23456789";
    private const int Length = 12;

    public static string Generate()
    {
        var all = Upper + Lower + Digits;
        var chars = new List<char>
        {
            Upper[RandomNumberGenerator.GetInt32(Upper.Length)],
            Lower[RandomNumberGenerator.GetInt32(Lower.Length)],
            Digits[RandomNumberGenerator.GetInt32(Digits.Length)]
        };
        while (chars.Count < Length)
        {
            chars.Add(all[RandomNumberGenerator.GetInt32(all.Length)]);
        }

        // Zorunlu karakterler hep başta olmasın diye karıştır
        var array = chars.ToArray();
        RandomNumberGenerator.Shuffle(array.AsSpan());
        return new string(array);
    }
}
