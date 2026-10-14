using EventPhotoFinder.Options;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace EventPhotoFinder.Services.Chat;

public sealed record ChatEmailNotification(long MessageId, string Name, string Email, string Preview, int Count, DateTime SentAt);

public interface IChatEmailSender
{
    Task SendAsync(ChatEmailNotification notification, CancellationToken ct);
}

public sealed class ChatEmailSender(IOptions<ChatEmailOptions> options) : IChatEmailSender
{
    public async Task SendAsync(ChatEmailNotification notification, CancellationToken ct)
    {
        var settings = options.Value;
        var message = CreateMessage(settings, notification);
        using var smtp = new MailKit.Net.Smtp.SmtpClient { Timeout = 30000 };
        await smtp.ConnectAsync(settings.Host, settings.Port, settings.Port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls, ct);
        await smtp.AuthenticateAsync(settings.Username, settings.Password, ct);
        await smtp.SendAsync(message, ct);
        // Once SMTP accepted the message, a failure during QUIT must not retry it.
        try { await smtp.DisconnectAsync(true, ct); }
        catch (Exception ex) when (ex is IOException or MailKit.ProtocolException or OperationCanceledException) { }
    }

    public static MimeMessage CreateMessage(ChatEmailOptions settings, ChatEmailNotification notification)
    {
        var name = notification.Name.Replace('\r', ' ').Replace('\n', ' ');
        var message = new MimeMessage();
        message.From.Add(MailboxAddress.Parse(settings.From));
        message.To.Add(MailboxAddress.Parse(settings.To));
        message.Subject = $"[CDShot] Bạn có tin nhắn mới từ {name}";
        message.MessageId = $"chat-{notification.MessageId}@{new Uri(settings.PublicBaseUrl).Host}";
        message.Body = new TextPart("plain") { Text =
            $"Thợ ảnh {name} ({notification.Email}) đã gửi {notification.Count} tin nhắn khi quản trị viên không online.\n\n" +
            $"Tin mới nhất lúc {notification.SentAt.AddHours(7):dd/MM/yyyy HH:mm} (giờ Việt Nam):\n{notification.Preview}\n\n" +
            $"Mở hộp thư để trả lời: {settings.PublicBaseUrl.TrimEnd('/')}/Admin/Chat\n\n" +
            "Đây là thông báo tự động từ CDShot. Vui lòng trả lời thợ ảnh trên website." };
        return message;
    }
}
