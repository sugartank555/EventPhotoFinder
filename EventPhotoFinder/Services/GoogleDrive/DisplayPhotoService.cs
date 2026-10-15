using System.Security.Cryptography;
using System.Text;
using EventPhotoFinder.Models;
using EventPhotoFinder.Models.Enums;
using EventPhotoFinder.Services.Photographer;
using Microsoft.Extensions.Options;
using SkiaSharp;

namespace EventPhotoFinder.Services.GoogleDrive;

public sealed class DisplayPhotoService(PrivatePhotoStorage storage, IOptions<GoogleDriveOptions> options, PhotoWorkLimiter? limiter = null)
{


    // Display copies are disposable; never replace the source used by recognition/downloads.
    public async Task<string?> GetRelativeAsync(HinhAnh photo, bool thumbnail, CancellationToken ct)
    {
        using var measurement = PhotoPipelineMetrics.Measure("display.resolve");
        // Display variants are published together by the durable import worker.
        if (photo.DuongDanAnhNho?.EndsWith("-grid-v4.jpg", StringComparison.Ordinal) == true ||
            photo.DuongDanAnhNho?.EndsWith("-thumb-v2.jpg", StringComparison.Ordinal) == true)
        {
            if (thumbnail || photo.TrangThaiNhapAnh != TrangThaiXuLy.HoanThanh) return photo.DuongDanAnhNho;
            if (photo.DuongDanAnhXemTruoc != null) return DrivePreviewStorage.DetailPath(photo.DuongDanAnhXemTruoc);
        }
        var revision = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
            $"{photo.DuongDanAnhNho}|{photo.DuongDanAnhXemTruoc}|{photo.PhienBanNguon}|{photo.MaKiemTraNguon}|{photo.NgaySuaNguon:O}|{photo.TrangThaiNhapAnh}")));
        var relative = $"albums/{photo.AlbumId}/display/{photo.Id}-{revision}-{(thumbnail ? "grid" : "detail")}-v1.jpg";
        if (await ExistsAsync(relative, ct)) return relative;
        using var work = await (limiter ?? PhotoWorkLimiter.Default).EnterAsync(relative, ct);
        {
            if (await ExistsAsync(relative, ct)) return relative;
            var source = await storage.GetLocalPathAsync(photo.DuongDanAnhNho, ct);
            if (source == null) return null;
            {
                using var stream = File.OpenRead(source);
                using var codec = SKCodec.Create(stream);
                if (codec == null) throw new DriveException("IMAGE_INVALID", "Không đọc được ảnh xem trước.");
                var info = codec.Info;
                if (info.Width <= 0 || info.Height <= 0 || (long)info.Width * info.Height > Math.Clamp(options.Value.MaxPixels, 1_000_000, 60_000_000))
                    throw new DriveException("IMAGE_PIXELS", "Ảnh vượt giới hạn số pixel cho phép.");
                using var bitmap = new SKBitmap(new SKImageInfo(info.Width, info.Height, SKColorType.Rgba8888, SKAlphaType.Premul));
                if (codec.GetPixels(bitmap.Info, bitmap.GetPixels()) != SKCodecResult.Success)
                    throw new DriveException("IMAGE_INVALID", "Không giải mã được ảnh xem trước.");
                var rotated = codec.EncodedOrigin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
                var width = rotated ? info.Height : info.Width;
                var height = rotated ? info.Width : info.Height;
                var scale = Math.Min(1d, (thumbnail ? 960d : 1920d) / Math.Max(width, height));
                using var output = new SKBitmap(Math.Max(1, (int)(width * scale)), Math.Max(1, (int)(height * scale)));
                using (var canvas = new SKCanvas(output))
                using (var image = SKImage.FromBitmap(bitmap))
                {
                    canvas.Clear(SKColors.White);
                    canvas.Scale((float)scale);
                    switch (codec.EncodedOrigin)
                    {
                        case SKEncodedOrigin.TopRight: canvas.Translate(info.Width, 0); canvas.Scale(-1, 1); break;
                        case SKEncodedOrigin.BottomRight: canvas.Translate(info.Width, info.Height); canvas.RotateDegrees(180); break;
                        case SKEncodedOrigin.BottomLeft: canvas.Translate(0, info.Height); canvas.Scale(1, -1); break;
                        case SKEncodedOrigin.LeftTop: canvas.RotateDegrees(90); canvas.Scale(1, -1); break;
                        case SKEncodedOrigin.RightTop: canvas.Translate(info.Height, 0); canvas.RotateDegrees(90); break;
                        case SKEncodedOrigin.RightBottom: canvas.Translate(info.Height, info.Width); canvas.RotateDegrees(90); canvas.Scale(-1, 1); break;
                        case SKEncodedOrigin.LeftBottom: canvas.Translate(0, info.Width); canvas.RotateDegrees(-90); break;
                    }
                    canvas.DrawImage(image, 0, 0, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None));
                }
                using var encoded = output.Encode(SKEncodedImageFormat.Jpeg, thumbnail ? 78 : 82);
                try {await storage.WriteAsync(relative, encoded.ToArray(), ct);}
                catch(PlanLimitException){return photo.DuongDanAnhNho;}
                return relative;
            }

        }

    }

    private async Task<bool> ExistsAsync(string relative, CancellationToken ct)
        => File.Exists(storage.Resolve(relative)) || await storage.GetRemoteUrlAsync(relative, null, ct) != null;
}
