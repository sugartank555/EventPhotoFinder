namespace EventPhotoFinder.Options;
public sealed class PhotographerOptions
{
    public string DataRoot { get; set; } = "App_Data";
    // Set to the real HTTPS origin on deployment; do not trust arbitrary Host headers in share links.
    public string PublicBaseUrl { get; set; } = "";
    public bool VisitorEnabled { get; set; } = true;
}
