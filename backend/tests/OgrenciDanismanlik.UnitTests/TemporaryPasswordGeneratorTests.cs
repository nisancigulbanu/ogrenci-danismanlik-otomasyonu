using OgrenciDanismanlik.Infrastructure.Identity;

namespace OgrenciDanismanlik.UnitTests;

public class TemporaryPasswordGeneratorTests
{
    [Fact]
    public void Generated_passwords_satisfy_password_rules_and_avoid_ambiguous_characters()
    {
        for (var i = 0; i < 200; i++)
        {
            var password = TemporaryPasswordGenerator.Generate();

            Assert.Equal(12, password.Length);
            Assert.Contains(password, char.IsUpper);
            Assert.Contains(password, char.IsLower);
            Assert.Contains(password, char.IsDigit);
            Assert.DoesNotContain(password, c => "0O1lI".Contains(c));
        }
    }

    [Fact]
    public void Generated_passwords_are_different()
    {
        var passwords = Enumerable.Range(0, 50).Select(_ => TemporaryPasswordGenerator.Generate()).ToHashSet();

        Assert.Equal(50, passwords.Count);
    }
}
