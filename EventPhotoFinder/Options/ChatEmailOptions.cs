using MimeKit;

namespace EventPhotoFinder.Options;

public sealed class ChatEmailOptions
{
    public bool Enabled { get; set; }
    public string Host { get; set; } = "smtp.gmail.com";
    public int Port { get; set; } = 587;
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";
    public string From { get; set; } = "";
    public string To { get; set; } = "";
    public string PublicBaseUrl { get; set; } = "";
    public int CooldownMinutes { get; set; } = 5;

    public bool IsValid() => !Enabled || (!string.IsNullOrWhiteSpace(Host) && Port is 465 or 587 &&
        !string.IsNullOrWhiteSpace(Username) && !string.IsNullOrWhiteSpace(Password) &&
        MailboxAddress.TryParse(From, out _) && MailboxAddress.TryParse(To, out _) &&
        Uri.TryCreate(PublicBaseUrl, UriKind.Absolute, out var url) && url.Scheme == "https" &&
        string.IsNullOrEmpty(url.UserInfo) && string.IsNullOrEmpty(url.Query) && string.IsNullOrEmpty(url.Fragment) &&
        CooldownMinutes is >= 1 and <= 60);
}
