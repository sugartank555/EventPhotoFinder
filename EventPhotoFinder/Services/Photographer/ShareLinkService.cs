using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using EventPhotoFinder.Models;
using EventPhotoFinder.Options;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace EventPhotoFinder.Services.Photographer;
public sealed class ShareLinkService
{
    private readonly IDataProtector _protector;
    private readonly PhotographerOptions _options;
    public ShareLinkService(IDataProtectionProvider protection, IOptions<PhotographerOptions> options)
    {
        _protector = protection.CreateProtector("EventPhotoFinder.AlbumShare.v1");
        _options = options.Value;
    }
    public static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    public static bool IsCustomSlug(string slug) => slug.Length is >= 3 and <= 80
        && Regex.IsMatch(slug, @"^[a-z0-9][a-z0-9-]*[a-z0-9]$")
        && !(slug.Length == 64 && slug.All(Uri.IsHexDigit));
    public void Rotate(Album album)
    {
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        album.MaChiaSeMaHoa = Hash(token);
        album.MaChiaSeBaoVe = _protector.Protect(token);
        album.DuoiLinkChiaSe = null;
        album.NgayCapNhat = DateTime.UtcNow;
    }
    public string? GetLink(Album album)
    {
        if (string.IsNullOrWhiteSpace(album.MaChiaSeBaoVe) || !Uri.TryCreate(_options.PublicBaseUrl, UriKind.Absolute, out var origin)
            || origin.Scheme != "https" && !(origin.Scheme == "http" && origin.IsLoopback) || origin.UserInfo.Length != 0) return null;
        try
        {
            var token = _protector.Unprotect(album.MaChiaSeBaoVe);
            if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(Hash(token)), Encoding.UTF8.GetBytes(album.MaChiaSeMaHoa))) return null;
            var suffix = album.DuoiLinkChiaSe;
            if (suffix != null && !IsCustomSlug(suffix)) return null;
            return $"{origin.GetLeftPart(UriPartial.Authority)}/a/{suffix ?? token}";
        }
        catch (CryptographicException) { return null; }
    }
    public static bool TryParseDrive(string? link, out string folder, out string? resourceKey)
    {
        folder = ""; resourceKey = null;
        if (!Uri.TryCreate(link, UriKind.Absolute, out var uri) || uri.Scheme != "https" || uri.Host != "drive.google.com" || !uri.IsDefaultPort || uri.UserInfo.Length > 0) return false;
        var match = Regex.Match(uri.AbsolutePath, @"^/drive/(?:u/\d+/)?folders/([A-Za-z0-9_-]{1,200})/?$");
        if (!match.Success) return false;
        var query = QueryHelpers.ParseQuery(uri.Query);
        if (query.TryGetValue("resourcekey", out var keys))
        {
            if (keys.Count != 1 || keys[0] is not string key || !Regex.IsMatch(key, @"^[A-Za-z0-9_-]{1,500}$")) return false;
            resourceKey = key;
        }
        folder = match.Groups[1].Value;
        return true;
    }
}
