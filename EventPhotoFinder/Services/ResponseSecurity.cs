namespace EventPhotoFinder.Services;

public static class ResponseSecurity
{
    public static void Apply(HttpContext context)
    {
        context.Response.Headers["X-Content-Type-Options"]="nosniff";
        context.Response.Headers["X-Frame-Options"]="SAMEORIGIN";
        var privatePage=new[]{"/a","/Photographer","/Admin","/TaiKhoan","/hubs"}.Any(path=>context.Request.Path.StartsWithSegments(path,StringComparison.OrdinalIgnoreCase));
        context.Response.Headers["Referrer-Policy"]=privatePage?"no-referrer":"strict-origin-when-cross-origin";
        if(privatePage){context.Response.Headers.CacheControl="no-store";context.Response.Headers["X-Robots-Tag"]="noindex, nofollow";}
    }
}
