namespace EventPhotoFinder.Services;

public static class PublicWebsite
{
    // Never generate canonical links from the incoming Host header.
    public static string? Url(string? origin, string path)
    {
        if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps ||
            !string.IsNullOrEmpty(uri.UserInfo) || uri.AbsolutePath != "/" || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment)) return null;
        if (!path.StartsWith('/') || path.StartsWith("//")) return null;
        return uri.GetLeftPart(UriPartial.Authority) + path;
    }
}
