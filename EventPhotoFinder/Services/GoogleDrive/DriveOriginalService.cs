using System.Security.Cryptography;
using System.Text;
using EventPhotoFinder.Models;
using EventPhotoFinder.Services.Photographer;
using SkiaSharp;
namespace EventPhotoFinder.Services.GoogleDrive;

public sealed class DriveOriginalService(IGoogleDriveClient drive, PrivatePhotoStorage storage)
{
    private static readonly SemaphoreSlim Downloads = new(1);
    public async Task<string?> GetRemoteUrlAsync(HinhAnh photo,string? downloadName,CancellationToken ct)
    {
        if(!storage.RemoteEnabled)return null;
        if(photo.DuongDanAnhXemTruoc!=null && (photo.DuongDanAnhXemTruoc.EndsWith("-original.jpg") || photo.DuongDanAnhXemTruoc.EndsWith("-original.png")))
        {var url=await storage.GetRemoteUrlAsync(photo.DuongDanAnhXemTruoc,downloadName,ct);if(url!=null)return url;}
        var revision=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{photo.MaTepDrive}|{photo.PhienBanNguon}|{photo.MaKiemTraNguon}|{photo.NgaySuaNguon:O}")));
        foreach(var ext in new[]{".jpg",".png"}){var url=await storage.GetRemoteUrlAsync($"albums/{photo.AlbumId}/originals/{photo.Id}-{revision}"+ext,downloadName,ct);if(url!=null)return url;}
        var path=await GetPathAsync(photo,ct);
        var relative=Path.GetRelativePath(storage.RootPath,path).Replace((char)92,(char)47);
        var signed=await storage.GetRemoteUrlAsync(relative,downloadName,ct);
        if(signed!=null)storage.EvictLocalPath(path);
        return signed;
    }
    public void ReleaseLocalPath(string path)=>storage.EvictLocalPath(path);
    public async Task<string> GetPathAsync(HinhAnh photo, CancellationToken ct)
    {
        var imported = await storage.GetLocalPathAsync(photo.DuongDanAnhXemTruoc,ct);
        if (imported != null && (imported.EndsWith("-original.jpg", StringComparison.OrdinalIgnoreCase) || imported.EndsWith("-original.png", StringComparison.OrdinalIgnoreCase)) && File.Exists(imported)) return imported;
        var revision = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{photo.MaTepDrive}|{photo.PhienBanNguon}|{photo.MaKiemTraNguon}|{photo.NgaySuaNguon:O}")));
        var prefix = $"albums/{photo.AlbumId}/originals/{photo.Id}-{revision}";
        await Downloads.WaitAsync(ct);
        try
        {
            foreach (var extension in new[] { ".jpg", ".png" })
            {
                var cached = await storage.GetLocalPathAsync(prefix + extension,ct);
                if (cached != null && File.Exists(cached)) return cached;
            }
            var file = new DriveImage(photo.MaTepDrive, photo.TenTepGoc, photo.LoaiTep, photo.KichThuocTep,
                photo.KhoaTaiNguyenDrive, photo.PhienBanNguon, photo.MaKiemTraNguon, photo.NgaySuaNguon, true);
            var bytes = await drive.DownloadAsync(file, ct);
            using var data = SKData.CreateCopy(bytes); using var codec = SKCodec.Create(data);
            if (codec == null || codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png))
                throw new DriveException("IMAGE_INVALID", "Nguồn Drive không trả về ảnh JPEG/PNG hợp lệ.");
            var path = storage.Resolve(prefix + (codec.EncodedFormat == SKEncodedImageFormat.Png ? ".png" : ".jpg"))
                ?? throw new DriveException("STORAGE_PATH", "Không truy cập được thư mục lưu ảnh gốc.");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await storage.WriteAsync(prefix + (codec.EncodedFormat == SKEncodedImageFormat.Png ? ".png" : ".jpg"),bytes,ct);
            return path;
        }
        finally { Downloads.Release(); }
    }
}


