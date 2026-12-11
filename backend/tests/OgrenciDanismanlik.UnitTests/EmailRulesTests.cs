using OgrenciDanismanlik.Application.Emails;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.UnitTests;

/// <summary>Mail kuralları (8.7): doğrulama, alan doldurma, adres seçimi, hatırlatma zamanı ve yeniden deneme.</summary>
public class EmailRulesTests
{
    private static readonly EmailFields Fields = new("Elif", "Şahin", "230201012", "Dr. Öğr. Üyesi Ayşe Kaya", "Bilgisayar Mühendisliği");

    [Fact]
    public void Render_fills_every_placeholder_and_keeps_other_braces()
    {
        var text = EmailRules.Render("Merhaba {ad} {soyad} ({ogrenciNo}) · {bolum} · {danisman} · {x y} · {{", Fields);

        Assert.Equal("Merhaba Elif Şahin (230201012) · Bilgisayar Mühendisliği · Dr. Öğr. Üyesi Ayşe Kaya · {x y} · {{", text);
    }

    [Theory]
    [InlineData(null, "Metin", "Mailin konusunu yazın.")]
    [InlineData("  ", "Metin", "Mailin konusunu yazın.")]
    [InlineData("Konu", "   ", "Mailin metnini yazın.")]
    [InlineData("Konu\r\nikinci", "Metin", "Konu tek satır olmalı.")]
    public void Validate_requires_subject_and_body(string? subject, string body, string expected) =>
        Assert.Equal(expected, EmailRules.Validate(subject, body));

    [Fact]
    public void Validate_limits_lengths_and_rejects_unknown_placeholders()
    {
        Assert.Null(EmailRules.Validate(new string('k', 150), new string('m', 5000)));
        Assert.Equal("Konu en fazla 150 karakter olabilir.", EmailRules.Validate(new string('k', 151), "Metin"));
        Assert.Equal("Metin en fazla 5000 karakter olabilir.", EmailRules.Validate("Konu", new string('m', 5001)));
        Assert.StartsWith("Bilinmeyen alan: {isim}.", EmailRules.Validate("Konu", "Merhaba {isim}"));
        Assert.StartsWith("Bilinmeyen alan: {Ad}.", EmailRules.Validate("{Ad}", "Metin"));   // büyük/küçük harf duyarlı
        Assert.Null(EmailRules.Validate("{bolum} duyurusu", "Merhaba {ad}, {danisman}"));
    }

    [Fact]
    public void Built_in_templates_are_valid()
    {
        Assert.All(BuiltInEmailTemplates.All, t =>
        {
            Assert.StartsWith(BuiltInEmailTemplates.KeyPrefix, t.Key);
            Assert.Null(EmailRules.ValidateTemplateName(t.Name));
            Assert.Null(EmailRules.Validate(t.Subject, t.Body));
        });
        Assert.Equal(BuiltInEmailTemplates.All.Count, BuiltInEmailTemplates.All.Select(t => t.Key).Distinct().Count());
    }

    [Theory]
    [InlineData(EmailAddressChoice.School, "kisisel@example.com", "okul@ogr.edu.tr")]
    [InlineData(EmailAddressChoice.Personal, "kisisel@example.com", "kisisel@example.com*")]
    [InlineData(EmailAddressChoice.Personal, null, "okul@ogr.edu.tr")]          // kişisel yoksa okul adresine
    [InlineData(EmailAddressChoice.Personal, "  ", "okul@ogr.edu.tr")]
    [InlineData(EmailAddressChoice.Both, "kisisel@example.com", "okul@ogr.edu.tr,kisisel@example.com*")]
    [InlineData(EmailAddressChoice.Both, null, "okul@ogr.edu.tr")]
    [InlineData(EmailAddressChoice.Both, "OKUL@ogr.edu.tr", "okul@ogr.edu.tr")]  // aynı adrese iki mail gitmez
    public void Addresses_follow_choice_and_fall_back_to_school(EmailAddressChoice choice, string? personal, string expected)
    {
        var addresses = EmailRules.Addresses("okul@ogr.edu.tr", personal, choice);
        Assert.Equal(expected, string.Join(",", addresses.Select(a => a.Address + (a.Source == EmailAddressSource.Personal ? "*" : ""))));
    }

    [Theory]
    [InlineData("2027-05-01", "2027-05-12", false, true)]    // 2 gün kaldı
    [InlineData("2027-05-01", "2027-05-10", false, true)]    // son gün
    [InlineData("2027-05-01", "2027-05-13", false, false)]   // 3 gün var, henüz erken
    [InlineData("2027-05-01", "2027-05-09", false, false)]   // son gün geçti
    [InlineData("2027-05-10", "2027-05-11", false, false)]   // bugün açıldı: öğrenciler zaten bildirim aldı
    [InlineData("2027-05-01", "2027-05-11", true, false)]    // danışman kapattı
    public void Reminder_is_due_close_to_the_deadline(string opens, string closes, bool closed, bool expected) =>
        Assert.Equal(expected, EmailRules.IsReminderDue(DateOnly.Parse(opens), DateOnly.Parse(closes),
            closed ? DateTime.UtcNow : null, new DateOnly(2027, 5, 10), daysBefore: 2));

    [Fact]
    public void Retry_waits_longer_then_gives_up()
    {
        Assert.Equal(TimeSpan.FromMinutes(5), EmailRules.RetryDelay(1));
        Assert.Equal(TimeSpan.FromMinutes(30), EmailRules.RetryDelay(2));
        Assert.Null(EmailRules.RetryDelay(3));
    }

    [Fact]
    public void Short_error_keeps_first_line_and_limits_length()
    {
        var error = EmailRules.ShortError(new InvalidOperationException("Bağlantı reddedildi\nayrıntı satırı"));
        Assert.Equal("InvalidOperationException: Bağlantı reddedildi", error);
        Assert.Equal(EmailRules.ErrorMaxLength, EmailRules.ShortError(new Exception(new string('x', 1000))).Length);
    }

    [Fact]
    public void Footers_name_the_advisor()
    {
        Assert.Contains("Dr. Ayşe Kaya tarafından gönderildi", EmailRules.ManualFooter("Dr. Ayşe Kaya", "akaya@okul.edu.tr"));
        Assert.Contains("(akaya@okul.edu.tr)", EmailRules.ManualFooter("Dr. Ayşe Kaya", "akaya@okul.edu.tr"));
        Assert.Contains("danışmanınız Dr. Ayşe Kaya adına otomatik", EmailRules.ReminderFooter("Dr. Ayşe Kaya"));
        Assert.Contains("öğrenciniz Ali Veli (220201001) tarafından gönderildi", EmailRules.StudentFooter("Ali Veli", "220201001", "a@ogr.test"));
        Assert.Contains("(a@ogr.test)", EmailRules.StudentFooter("Ali Veli", "220201001", "a@ogr.test"));
    }

    [Theory]
    [InlineData(" ", "Metin", "Mailin konusunu yazın.")]
    [InlineData("Konu\nikinci", "Metin", "Konu tek satır olmalı.")]
    [InlineData("Konu", " ", "Mailin metnini yazın.")]
    [InlineData("Konu", "{soru} serbest", null)]   // öğrencinin mailinde alan yok, süslü parantez serbest
    public void Student_message_is_validated_without_placeholders(string subject, string body, string? expected) =>
        Assert.Equal(expected, EmailRules.ValidateStudentMessage(subject, body));

    [Theory]
    [InlineData(EmailAddressSource.School, "test@kutu.com", "test@kutu.com", "[Test → ogr@okul.edu.tr] Konu")]   // OBİS adresi yönlendirilir
    [InlineData(EmailAddressSource.Personal, "test@kutu.com", "ogr@okul.edu.tr", "Konu")]                         // kişisel adres yönlendirilmez
    [InlineData(EmailAddressSource.Manual, "test@kutu.com", "ogr@okul.edu.tr", "Konu")]                           // elle girilen de yönlendirilmez
    [InlineData(EmailAddressSource.School, "", "ogr@okul.edu.tr", "Konu")]                                        // yönlendirme kapalı
    public void Test_redirect_only_changes_obis_addresses(EmailAddressSource source, string redirectTo, string expectedTo, string expectedSubject)
    {
        var envelope = new EmailEnvelope("ogr@okul.edu.tr", "danisman@okul.edu.tr", "Danışman", "Konu", "Metin");
        var result = EmailRules.ApplyTestRedirect(envelope, source, redirectTo);
        Assert.Equal((expectedTo, expectedSubject, "danisman@okul.edu.tr", "Metin"), (result.To, result.Subject, result.ReplyTo, result.Body));
    }

    [Theory]
    [InlineData("ben@gmail.com", null)]
    [InlineData("  ben@gmail.com ", null)]
    [InlineData("", "Mail adresini yazın.")]
    [InlineData("ben", "Geçerli bir mail adresi yazın (ör. ad@ornek.com).")]
    [InlineData("ben@gmail", "Geçerli bir mail adresi yazın (ör. ad@ornek.com).")]
    [InlineData("ben @gmail.com", "Geçerli bir mail adresi yazın (ör. ad@ornek.com).")]
    [InlineData("Ben <ben@gmail.com>", "Geçerli bir mail adresi yazın (ör. ad@ornek.com).")]
    [InlineData("a@x.com,b@y.com", "Geçerli bir mail adresi yazın (ör. ad@ornek.com).")]
    public void Manual_address_must_be_a_single_plain_address(string address, string? expected) =>
        Assert.Equal(expected, EmailRules.ValidateAddress(address));

    [Theory]
    [InlineData("ben@gmail.com", "ben@gmail.com", EmailAddressSource.Manual)]
    [InlineData(" OKUL@ogr.edu.tr ", "okul@ogr.edu.tr", EmailAddressSource.School)]        // kayıtlı okul adresi
    [InlineData("Kisisel@example.com", "kisisel@example.com", EmailAddressSource.Personal)] // formdaki kişisel adres
    public void Manual_address_keeps_the_source_of_a_known_address(string manual, string expectedAddress, EmailAddressSource expectedSource) =>
        Assert.Equal((expectedAddress, expectedSource), EmailRules.ManualAddress(manual, "okul@ogr.edu.tr", "kisisel@example.com"));

    [Fact]
    public void Form_fill_placeholders_render_and_built_in_template_uses_them()
    {
        var fields = Fields with { FormFilledPercent = 70, FormEmptyPercent = 30 };
        Assert.Equal("Doluluk %70, kalan %30", EmailRules.Render("Doluluk {formDoluluk}, kalan {formBos}", fields));

        var infoFormTemplate = BuiltInEmailTemplates.Find("builtin:bilgi-formu")!;
        Assert.Contains("{formDoluluk}", infoFormTemplate.Body);
        Assert.Contains("{formBos}", infoFormTemplate.Body);
        Assert.Null(BuiltInEmailTemplates.Find("builtin:mezuniyet"));
    }
}
