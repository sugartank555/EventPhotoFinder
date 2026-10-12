using System.Security.Cryptography;
using System.Text.Json;
using EventPhotoFinder.Data;
using EventPhotoFinder.Models;
using EventPhotoFinder.Models.Enums;
using EventPhotoFinder.Options;
using EventPhotoFinder.Services.Photographer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
namespace EventPhotoFinder.Services.Sharing;
public sealed record AlbumAccess(int AlbumId,string Revision,DateTime Expires,int[] PhotoIds,bool Filtered);
public sealed class SharedAlbumAccess(UngDungDbContext db,IDataProtectionProvider protection,IOptions<PhotographerOptions> options)
{
    private readonly IDataProtector protector=protection.CreateProtector("EventPhotoFinder.VisitorAccess.v1");
    public async Task<Album?> FindAsync(string token,CancellationToken ct)
    {
        if(!options.Value.VisitorEnabled)return null;
        var generated = token.Length == 64 && token.All(Uri.IsHexDigit);
        if (!generated && !ShareLinkService.IsCustomSlug(token)) return null;
        var hash = generated ? ShareLinkService.Hash(token) : null;
        return await db.Albums.AsNoTracking().Include(a=>a.Studio).ThenInclude(s=>s.NguoiDung)
            .FirstOrDefaultAsync(a=>(generated ? a.MaChiaSeMaHoa==hash : a.DuoiLinkChiaSe==token) && a.NgayHetHan>DateTime.UtcNow && a.TrangThai!=TrangThaiAlbum.DangXoa && a.TrangThai!=TrangThaiAlbum.HetHan && a.Studio.NguoiDung.DangHoatDong && a.Studio.NguoiDung.VaiTro==VaiTroNguoiDung.ThoAnh,ct);
    }
    public static string Revision(Album a)=>ShareLinkService.Hash($"{a.MaChiaSeMaHoa}|{a.MatKhauAlbumMaHoa}|{a.ChoPhepXemTatCaAnh}|{a.ChoPhepTaiAnh}");
    private static string CookieName(Album a)=>"EPF.Album."+a.MaChiaSeMaHoa[..16];
    public AlbumAccess? Read(HttpContext context,Album album)
    {
        if(!context.Request.Cookies.TryGetValue(CookieName(album),out var value))return null;
        try{
            var grant=JsonSerializer.Deserialize<AlbumAccess>(protector.Unprotect(value));
            return grant!=null && grant.AlbumId==album.Id && grant.Expires>DateTime.UtcNow && grant.Revision==Revision(album) && grant.PhotoIds!=null && grant.PhotoIds.Length<=100 ? grant:null;
        }catch(Exception ex)when(ex is CryptographicException or JsonException or FormatException){return null;}
    }
    public AlbumAccess Create(Album album,int[]? ids=null,bool filtered=false)=>new(album.Id,Revision(album),album.NgayHetHan<DateTime.UtcNow.AddHours(12)?album.NgayHetHan:DateTime.UtcNow.AddHours(12),ids??Array.Empty<int>(),filtered);
    public void Write(HttpContext context,Album album,string token,AlbumAccess grant)=>context.Response.Cookies.Append(CookieName(album),protector.Protect(JsonSerializer.Serialize(grant)),new CookieOptions{HttpOnly=true,Secure=context.Request.IsHttps,SameSite=SameSiteMode.Lax,Path="/a/"+token,Expires=new DateTimeOffset(DateTime.SpecifyKind(grant.Expires,DateTimeKind.Utc)),IsEssential=true});
    public AlbumAccess? Access(HttpContext context,Album album)=>Read(context,album) ?? (string.IsNullOrEmpty(album.MatKhauAlbumMaHoa)?Create(album):null);
    public static bool CanView(Album album,AlbumAccess grant,int photoId)=>album.ChoPhepXemTatCaAnh || grant.PhotoIds.Contains(photoId);
}
