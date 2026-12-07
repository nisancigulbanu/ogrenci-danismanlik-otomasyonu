using System.Collections.Concurrent;
using OgrenciDanismanlik.Application.Emails;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>Testlerde SMTP yerine: gönderilen mailleri bellekte tutar; FailFor'daki adreslere gönderim hata verir.</summary>
public sealed class FakeEmailSender : IEmailSender
{
    public ConcurrentQueue<EmailEnvelope> Sent { get; } = new();
    public ConcurrentDictionary<string, bool> FailFor { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Task SendAsync(EmailEnvelope envelope, CancellationToken cancellationToken = default)
    {
        if (FailFor.ContainsKey(envelope.To))
        {
            throw new InvalidOperationException("Sunucu maili reddetti (test).");
        }
        Sent.Enqueue(envelope);
        return Task.CompletedTask;
    }

    public void Reset()
    {
        Sent.Clear();
        FailFor.Clear();
    }
}
