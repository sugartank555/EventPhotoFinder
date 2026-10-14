using System.ComponentModel.DataAnnotations;

namespace EventPhotoFinder.Options;

public sealed class WebsiteOptions
{
    public string OperatorName { get; set; } = "";
    public string SupportEmail { get; set; } = "";
    public string PrivacyEmail { get; set; } = "";
    public string SupportUrl { get; set; } = "";
    public string BackupNotice { get; set; } = "";
    public bool IsValid() =>
        new[] { SupportEmail, PrivacyEmail }.All(v => string.IsNullOrEmpty(v) ||
            !v.Any(char.IsControl) && new EmailAddressAttribute().IsValid(v)) &&
        (string.IsNullOrEmpty(SupportUrl) || Uri.TryCreate(SupportUrl, UriKind.Absolute, out var url) &&
            url.Scheme == Uri.UriSchemeHttps && string.IsNullOrEmpty(url.UserInfo));
}
