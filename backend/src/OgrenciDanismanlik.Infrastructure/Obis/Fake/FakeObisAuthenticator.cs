using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using OgrenciDanismanlik.Application.Auth;

namespace OgrenciDanismanlik.Infrastructure.Obis.Fake;

/// <summary>
/// Uygulama içi sahte OBİS kimlik doğrulaması (testler, "Obis:Source = Fake"). Herkes için tek şifre: "Obis:Fake:Password".
/// Şifre tanımlı değilse hiçbir giriş kabul edilmez. E-postanın sistemde kayıtlı olup olmadığına giriş servisi ayrıca bakar.
/// </summary>
public sealed class FakeObisAuthenticator(IOptionsMonitor<ObisOptions> options) : IObisAuthenticator
{
    public Task<bool> VerifyAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        var expected = options.CurrentValue.Fake.Password;
        if (string.IsNullOrEmpty(expected))
        {
            return Task.FromResult(false);
        }
        // Sabit süreli karşılaştırma
        var valid = CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(Encoding.UTF8.GetBytes(password)), SHA256.HashData(Encoding.UTF8.GetBytes(expected)));
        return Task.FromResult(valid);
    }
}
