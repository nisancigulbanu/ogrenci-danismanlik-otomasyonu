using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using OgrenciDanismanlik.Application.Emails;

namespace OgrenciDanismanlik.Infrastructure.Email;

/// <summary>
/// SMTP ile düz metin mail gönderir (MailKit). Geliştirmede yerel Mailpit (localhost:1025, şifresiz), canlıda kurumsal
/// sunucu (Zimbra; adres ve hesap Bilgi İşlem'den gelince yalnızca "Email:Smtp" ayarı değişir).
/// </summary>
public sealed class SmtpEmailSender(IOptions<EmailOptions> options) : IEmailSender
{
    public async Task SendAsync(EmailEnvelope envelope, CancellationToken cancellationToken = default)
    {
        var settings = options.Value;
        var smtp = settings.Smtp;
        if (string.IsNullOrWhiteSpace(smtp.Host) || string.IsNullOrWhiteSpace(settings.FromAddress))
        {
            throw new InvalidOperationException("Mail sunucusu ayarlanmamış (Email:Smtp:Host, Email:FromAddress).");
        }

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(settings.FromName, settings.FromAddress));
        message.To.Add(MailboxAddress.Parse(envelope.To));
        if (!string.IsNullOrWhiteSpace(envelope.ReplyTo))
        {
            message.ReplyTo.Add(new MailboxAddress(envelope.ReplyToName ?? "", envelope.ReplyTo));
        }
        message.Subject = envelope.Subject;
        message.Body = new TextPart("plain") { Text = envelope.Body };

        using var client = new SmtpClient { Timeout = Math.Max(1, smtp.TimeoutSeconds) * 1000 };
        var security = smtp.Security switch
        {
            "None" => SecureSocketOptions.None,
            "SslOnConnect" => SecureSocketOptions.SslOnConnect,
            _ => SecureSocketOptions.StartTls
        };
        await client.ConnectAsync(smtp.Host, smtp.Port, security, cancellationToken);
        if (!string.IsNullOrEmpty(smtp.UserName))
        {
            await client.AuthenticateAsync(smtp.UserName, smtp.Password ?? "", cancellationToken);
        }
        await client.SendAsync(new SendRequest(message), cancellationToken);
        await client.DisconnectAsync(true, cancellationToken);
    }
}
