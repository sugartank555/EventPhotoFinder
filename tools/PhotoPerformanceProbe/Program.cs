using System.Diagnostics;
using System.Text.Json;
using EventPhotoFinder.Models;
using EventPhotoFinder.Models.Enums;
using EventPhotoFinder.Options;
using EventPhotoFinder.Services.GoogleDrive;
using EventPhotoFinder.Services.Photographer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using SkiaSharp;

// Local synthetic benchmark: no credentials, database, network, or real album files.
var root = Path.Combine(Directory.GetCurrentDirectory(), "artifacts", "epf-photo-probe-" + Guid.NewGuid().ToString("N"));
var driveOptions = Microsoft.Extensions.Options.Options.Create(new GoogleDriveOptions());
var storage = new PrivatePhotoStorage(new EnvironmentStub { ContentRootPath = root }, Microsoft.Extensions.Options.Options.Create(new PhotographerOptions()), NullLogger<PrivatePhotoStorage>.Instance);
var variants = new DrivePreviewStorage(storage, driveOptions);
var display = new DisplayPhotoService(storage, driveOptions);
try
{
    using var image = new SKBitmap(3000, 2000);
    var pixels = new SKColor[3000 * 2000]; var random = new Random(17);
    for (var i = 0; i < pixels.Length; i++) {
        var noise = random.Next(32);
        pixels[i] = new SKColor((byte)((i % 3000 / 12 + noise) % 256), (byte)((i / 3000 / 8 + noise) % 256), (byte)(100 + noise));
    }
    image.Pixels = pixels;
    using var encoded = image.Encode(SKEncodedImageFormat.Jpeg, 95); var original = encoded.ToArray();
    // Warm native libraries/JIT before collecting five independent samples.
    Legacy(original); await variants.SaveAsync(1, original, default);
    var before = new List<object>(); var after = new List<object>();
    for (var n = 0; n < 5; n++) {
        var watch = Stopwatch.StartNew(); var legacy = Legacy(original); var legacyMs = watch.Elapsed.TotalMilliseconds;
        before.Add(new { processingMs = legacyMs, privateGridBytes = legacy.Grid.Length, sharedGridBytes = legacy.ImportedBytes, detailBytes = original.Length, storedVariantBytes = legacy.Stored, displayDecodes = 2 });
        watch.Restart(); var saved = await variants.SaveAsync(2, original, default); var importMs = watch.Elapsed.TotalMilliseconds;
        var photo = new HinhAnh { Id = n+1, AlbumId = 2, DuongDanAnhNho = saved.Thumbnail, DuongDanAnhXemTruoc = saved.Preview, TrangThaiNhapAnh = TrangThaiXuLy.HoanThanh };
        watch.Restart(); var grid = await display.GetRelativeAsync(photo, true, default); var detail = await display.GetRelativeAsync(photo, false, default); var coldMs = watch.Elapsed.TotalMilliseconds;
        watch.Restart(); await display.GetRelativeAsync(photo, true, default); await display.GetRelativeAsync(photo, false, default); var warmMs = watch.Elapsed.TotalMilliseconds;
        if (!original.SequenceEqual(await File.ReadAllBytesAsync(storage.Resolve(saved.Preview)!))) throw new Exception("Original bytes changed");
        var gridBytes = new FileInfo(storage.Resolve(grid)!).Length; var detailBytes = new FileInfo(storage.Resolve(detail)!).Length;
        after.Add(new { processingMs = importMs, coldResolveMs = coldMs, warmResolveMs = warmMs, gridBytes, detailBytes, storedVariantBytes = gridBytes+detailBytes, displayDecodes = 0 });
    }
    Console.WriteLine(JsonSerializer.Serialize(new { source="synthetic JPEG 3000x2000, seeded noise/gradient, local disk, five samples; before detailBytes is the shared lightbox original", originalBytes=original.Length, before, after }, new JsonSerializerOptions { WriteIndented=true }));
}
finally { if (Directory.Exists(root)) Directory.Delete(root, true); }

static (byte[] Grid, long Stored, int ImportedBytes) Legacy(byte[] original)
{
    // Reproduce previous import (2400px/q100) plus cold display (960/q78, 1920/q82), top-left orientation.
    var imported = Resize(original,2400,100,false);
    var grid = Resize(imported,960,78,true);
    var detail = Resize(original,1920,82,true);
    return (grid, imported.Length+grid.Length+detail.Length, imported.Length);
}
static byte[] Resize(byte[] bytes,int edge,int quality,bool linear)
{
    using var source = SKBitmap.Decode(bytes); var scale=Math.Min(1d,edge/(double)Math.Max(source.Width,source.Height));
    using var output = new SKBitmap((int)(source.Width*scale),(int)(source.Height*scale));
    using(var canvas=new SKCanvas(output)) { canvas.Clear(SKColors.White); canvas.Scale((float)scale);
        if(linear){using var image=SKImage.FromBitmap(source);canvas.DrawImage(image,0,0,new SKSamplingOptions(SKFilterMode.Linear,SKMipmapMode.None));}
        else canvas.DrawBitmap(source,0,0);
    }
    using var encoded=output.Encode(SKEncodedImageFormat.Jpeg,quality);return encoded.ToArray();
}
sealed class EnvironmentStub : IWebHostEnvironment
{
    public string ApplicationName {get;set;}="Probe"; public string EnvironmentName {get;set;}="Testing";
    public string ContentRootPath {get;set;}=""; public string WebRootPath {get;set;}="";
    public IFileProvider ContentRootFileProvider {get;set;}=new NullFileProvider(); public IFileProvider WebRootFileProvider {get;set;}=new NullFileProvider();
}
