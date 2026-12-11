using OgrenciDanismanlik.Application.Auth;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.UnitTests;

/// <summary>KVKK onay maddeleri ve öğrencinin rıza durumu (9.3).</summary>
public class KvkkConsentRulesTests
{
    private static readonly DateTime T0 = new(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Student_must_accept_every_student_item()
    {
        Assert.Empty(KvkkConsentRules.Missing(true, ["notice", "advisor-access", "special-data", "scholarship"]));
        Assert.Single(KvkkConsentRules.Missing(true, ["notice", "advisor-access", " SCHOLARSHIP "]));
        Assert.Equal(4, KvkkConsentRules.Missing(true, null).Count);
        // Personel maddeleri ve bilinmeyen anahtarlar öğrenciye sayılmaz
        Assert.Equal(3, KvkkConsentRules.Missing(true, ["notice", "confidentiality", "hepsi"]).Count);
    }

    [Fact]
    public void Staff_accepts_notice_and_confidentiality_pledge()
    {
        Assert.Empty(KvkkConsentRules.Missing(false, ["notice", "confidentiality"]));
        Assert.Single(KvkkConsentRules.Missing(false, ["notice"]));
    }

    [Fact]
    public void Status_is_given_only_when_all_items_are_granted_in_current_version()
    {
        Assert.Equal(ConsentStatus.Pending, KvkkConsentRules.StatusOf([], "4.0"));
        Assert.Equal(ConsentStatus.Given, KvkkConsentRules.StatusOf(Granted("4.0", T0), "4.0"));
        // Eski sürüm onaylı: yeni sürüm bekleniyor
        Assert.Equal(ConsentStatus.Pending, KvkkConsentRules.StatusOf(Granted("3.0", T0), "4.0"));
    }

    [Fact]
    public void Latest_record_per_item_wins()
    {
        var withdrawn = Granted("4.0", T0).Append((ConsentKind.SpecialCategoryData, "4.0", false, T0.AddDays(1))).ToList();
        Assert.Equal(ConsentStatus.Withdrawn, KvkkConsentRules.StatusOf(withdrawn, "4.0"));

        var givenAgain = withdrawn.Concat(Granted("4.0", T0.AddDays(2))).ToList();
        Assert.Equal(ConsentStatus.Given, KvkkConsentRules.StatusOf(givenAgain, "4.0"));
    }

    private static IEnumerable<(ConsentKind, string, bool, DateTime)> Granted(string version, DateTime at) =>
        KvkkConsentRules.StudentItems.Select(i => (i.Kind, version, true, at));
}
