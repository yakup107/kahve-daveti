using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

sealed class MailWorker(InviteStore store, InviteSettings settings, ILogger<MailWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var delay = TimeSpan.FromSeconds(5);
            try
            {
                var notice = await store.NextNoticeAsync(stoppingToken);
                if (notice is not null)
                {
                    await SendAsync(notice, stoppingToken);
                    await store.CompleteNoticeAsync(notice.Id, stoppingToken);
                    continue;
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                logger.LogWarning("Bildirim kuyruğu 60 saniye sonra yeniden denenecek. Hata türü: {Type}", exception.GetType().Name);
                delay = TimeSpan.FromMinutes(1);
            }
            await Task.Delay(delay, stoppingToken);
        }
    }

    private async Task SendAsync(Notice notice, CancellationToken ct)
    {
        var message = new MimeMessage();
        message.From.Add(settings.From);
        message.To.Add(settings.To);
        message.MessageId = $"coffee-{Convert.ToHexString(settings.TokenHash[..8])}-{notice.Id}@{settings.From.Domain}";
        message.Subject = notice.MeetingAt is null ? "Kahve davetine cevap geldi" : "Kahve için saat önerisi geldi";
        var answer = notice.Accepted ? "Olur, neden olmasın?" : "Belki başka zaman";
        message.Body = new TextPart("plain")
        {
            Text = $"Cevap: {answer}\nKayıt zamanı (UTC): {notice.RecordedAt:yyyy-MM-dd HH:mm:ss zzz}\n" +
                (notice.MeetingAt is { } meeting ? $"Önerilen buluşma: {meeting:yyyy-MM-dd HH:mm zzz}\n" : "")
        };

        using var smtp = new SmtpClient { Timeout = 10000 };
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        var security = settings.SmtpPort == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;
        await smtp.ConnectAsync(settings.SmtpHost, settings.SmtpPort, security, timeout.Token);
        await smtp.AuthenticateAsync(settings.SmtpUser, settings.SmtpPassword, timeout.Token);
        await smtp.SendAsync(FormatOptions.Default, new SmtpSendRequest(message), timeout.Token);
    }
}
