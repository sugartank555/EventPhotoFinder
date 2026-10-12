using EventPhotoFinder.Services.Photographer;
using Microsoft.Extensions.Options;
using SkiaSharp;
namespace EventPhotoFinder.Services.GoogleDrive;
public sealed record StoredDrivePreview(string Thumbnail, string Preview, int Width, int Height);
public sealed class DrivePreviewStorage(PrivatePhotoStorage storage, IOptions<GoogleDriveOptions> options)
{
    public async Task<StoredDrivePreview> SaveAsync(int albumId, byte[] bytes, CancellationToken ct, bool keepOriginal = true)
    {
        using var data = SKData.CreateCopy(bytes); using var codec = SKCodec.Create(data);
        if (codec == null || codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png)) throw new DriveException("IMAGE_INVALID", "Tệp không phải ảnh JPEG/PNG hợp lệ.");
        var info = codec.Info;
        if (info.Width <= 0 || info.Height <= 0 || (long)info.Width * info.Height > Math.Clamp(options.Value.MaxPixels, 1_000_000, 60_000_000)) throw new DriveException("IMAGE_PIXELS", "Ảnh vượt giới hạn số pixel cho phép.");
        using var bitmap = new SKBitmap(new SKImageInfo(info.Width,info.Height,SKColorType.Rgba8888,SKAlphaType.Premul));
        if (codec.GetPixels(bitmap.Info,bitmap.GetPixels()) != SKCodecResult.Success) throw new DriveException("IMAGE_INVALID", "Không giải mã được ảnh từ Drive.");
        var rotated = codec.EncodedOrigin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var width = rotated ? info.Height : info.Width; var height = rotated ? info.Width : info.Height;
        var prefix = $"albums/{albumId}/{Guid.NewGuid():N}";
        var result = new StoredDrivePreview(prefix+(keepOriginal ? "-grid-v3.jpg" : "-thumb.jpg"),prefix+(keepOriginal ? (codec.EncodedFormat == SKEncodedImageFormat.Png ? "-original.png" : "-original.jpg") : "-preview.jpg"),width,height);
        try {
            await WriteAsync(result.Thumbnail,2400);
            if (keepOriginal) {
                var path = storage.Resolve(result.Preview) ?? throw new DriveException("STORAGE_PATH", "Không truy cập được thư mục ảnh.");
                await storage.WriteAsync(result.Preview, bytes, ct);
            } else await WriteAsync(result.Preview,1600);
            return result;
        }
        catch { await DeleteAsync(result.Thumbnail); await DeleteAsync(result.Preview); throw; }
        async Task WriteAsync(string relative, int edge)
        {
            var scale = Math.Min(1d,edge/(double)Math.Max(width,height));
            using var output = new SKBitmap(Math.Max(1,(int)(width*scale)),Math.Max(1,(int)(height*scale)));
            using(var canvas = new SKCanvas(output))
            {
                canvas.Clear(SKColors.White); canvas.Scale((float)scale);
                switch(codec.EncodedOrigin)
                {
                    case SKEncodedOrigin.TopRight: canvas.Translate(info.Width,0); canvas.Scale(-1,1); break;
                    case SKEncodedOrigin.BottomRight: canvas.Translate(info.Width,info.Height); canvas.RotateDegrees(180); break;
                    case SKEncodedOrigin.BottomLeft: canvas.Translate(0,info.Height); canvas.Scale(1,-1); break;
                    case SKEncodedOrigin.LeftTop: canvas.RotateDegrees(90); canvas.Scale(1,-1); break;
                    case SKEncodedOrigin.RightTop: canvas.Translate(info.Height,0); canvas.RotateDegrees(90); break;
                    case SKEncodedOrigin.RightBottom: canvas.Translate(info.Height,info.Width); canvas.RotateDegrees(90); canvas.Scale(-1,1); break;
                    case SKEncodedOrigin.LeftBottom: canvas.Translate(0,info.Width); canvas.RotateDegrees(-90); break;
                }
                canvas.DrawBitmap(bitmap,0,0);
            }
            using var encoded = output.Encode(SKEncodedImageFormat.Jpeg,100);
            var path = storage.Resolve(relative) ?? throw new DriveException("STORAGE_PATH", "Không truy cập được thư mục ảnh.");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await storage.WriteAsync(relative,encoded.ToArray(),ct);
        }
    }
    public async Task<byte[]?> ReadOriginalAsync(string? relative, CancellationToken ct)
    {
        if (relative == null || !(relative.EndsWith("-original.jpg") || relative.EndsWith("-original.png"))) return null;
        var path = await storage.GetLocalPathAsync(relative,ct); if (path == null || !File.Exists(path)) return null;
        if (new FileInfo(path).Length > Math.Clamp(options.Value.MaxFileMegabytes,1,200) * 1024L * 1024) return null;
        return await File.ReadAllBytesAsync(path,ct);
    }
    public async Task DeleteAsync(string? relative)
    {
        if (relative == null || !relative.StartsWith("albums/",StringComparison.Ordinal)) return;
        await storage.DeleteAsync(relative);
    }
}



