namespace EventPhotoFinder.Options;
public sealed class PhotographerOptions
{
    public string DataRoot { get; set; } = "App_Data";
    // Set to the real HTTPS origin on deployment; do not trust arbitrary Host headers in share links.
    public string PublicBaseUrl { get; set; } = "";
    // Enable only after these hosts and the canonical domain have working DNS and TLS.
    public string[] RedirectFromHosts { get; set; } = [];
    public bool VisitorEnabled { get; set; } = true;
}
