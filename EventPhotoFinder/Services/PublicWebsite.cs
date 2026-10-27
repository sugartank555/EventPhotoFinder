namespace EventPhotoFinder.Services;

public static class PublicWebsite
{
    public static string? RedirectLocation(HttpRequest request, Options.PhotographerOptions options)
    {
        // Only navigation requests migrate across hosts. Existing POST forms require a fresh login/token.
        if (!HttpMethods.IsGet(request.Method) && !HttpMethods.IsHead(request.Method)) return null;
        var origin = Url(options.PublicBaseUrl, "/");
        if (origin == null || !options.RedirectFromHosts.Contains(request.Host.Host, StringComparer.OrdinalIgnoreCase)) return null;
        var target = new Uri(origin);
        if (string.Equals(request.Host.Host, target.Host, StringComparison.OrdinalIgnoreCase)) return null;
        return Microsoft.AspNetCore.Http.Extensions.UriHelper.BuildAbsolute(target.Scheme,
            new HostString(target.Authority), request.PathBase, request.Path, request.QueryString);
    }

    // Never generate canonical links from the incoming Host header.
    public static string? Url(string? origin, string path)
    {
        if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps ||
            !string.IsNullOrEmpty(uri.UserInfo) || uri.AbsolutePath != "/" || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment)) return null;
        if (!path.StartsWith('/') || path.StartsWith("//")) return null;
        return uri.GetLeftPart(UriPartial.Authority) + path;
    }
}
