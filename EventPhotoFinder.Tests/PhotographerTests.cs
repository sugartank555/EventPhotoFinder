using System.IO.Compression;
using EventPhotoFinder.Services.Storage;
using EventPhotoFinder.Services.FaceRecognition;
using EventPhotoFinder.Services.GoogleDrive;
using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using EventPhotoFinder.Areas.Photographer.ViewModels;
using EventPhotoFinder.Data;
using EventPhotoFinder.Models;
using EventPhotoFinder.Models.Enums;
using EventPhotoFinder.Options;
using EventPhotoFinder.Services.Photographer;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SkiaSharp;
using Xunit;

namespace EventPhotoFinder.Tests;
public sealed partial class PhotographerTests : IAsyncLifetime
{
    public HttpClient PreviewClient => _client;
    private SqliteConnection _connection = null!;
    private TestServer _server = null!;
    private HttpClient _client = null!;
    private readonly string _root = Path.Combine(Path.GetTempPath(), "epf-tests-" + Guid.NewGuid().ToString("N"));
    private int _studioA, _studioB, _albumA, _albumB, _photoA, _photoB;
    [Fact]
    public async Task SelfieAbove50MbUsingAlbumFormTokenReachesSearchInsteadOf400()
    {
        var page=await _client.GetAsync($"/Photographer/Album/ChiTiet/{_albumA}");
        var html=await page.Content.ReadAsStringAsync();
        var token=WebUtility.HtmlDecode(Regex.Match(html,"name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
        Assert.False(string.IsNullOrEmpty(token));
        var cookie=string.Join("; ",page.Headers.GetValues("Set-Cookie").Select(x=>x.Split(';')[0]));
        using var form=new MultipartFormDataContent();form.Add(new StringContent(token),"__RequestVerificationToken");
        form.Add(new StringContent(_albumA.ToString()),"albumId");form.Add(new StringContent("0.45"),"Nguong");form.Add(new StringContent("true"),"DongY");
        form.Add(new ByteArrayContent(new byte[51*1024*1024]),"selfie","large-selfie.jpg");
        using var request=new HttpRequestMessage(HttpMethod.Post,"/Photographer/KhuonMat/Tim"){Content=form};request.Headers.Add("Cookie",cookie);
        var response=await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        Assert.Equal(1,_server.Services.GetRequiredService<TestFaceEngine>().Calls);
        Assert.Contains("Tìm thấy",WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));
    }
    [Fact]
    public async Task SelectedZipContainsExactOriginalAndRejectsOtherStudioAndOversizedBatch()
    {
        using var scope=_server.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
        var photo=await db.HinhAnhs.SingleAsync(x=>x.Id==_photoA);photo.TrangThaiNhapAnh=TrangThaiXuLy.HoanThanh;photo.KichThuocTep=100;await db.SaveChangesAsync();
        var expected=await _server.Services.GetRequiredService<FakeDrive>().DownloadAsync(new DriveImage("id","photo.jpg","image/jpeg",100,null,null,null,null,true),default);
        var response=await PostAsync("/Photographer/HinhAnh/TaiNhieu",new(){["albumId"]=_albumA.ToString(),["hinhAnhIds"]=_photoA.ToString()});
        Assert.Equal(HttpStatusCode.OK,response.StatusCode);Assert.Equal("application/zip",response.Content.Headers.ContentType?.MediaType);
        using var memory=new MemoryStream(await response.Content.ReadAsByteArrayAsync());using var zip=new ZipArchive(memory,ZipArchiveMode.Read);
        Assert.Single(zip.Entries);await using var source=zip.Entries[0].Open();using var original=new MemoryStream();await source.CopyToAsync(original);Assert.Equal(expected,original.ToArray());
        Assert.Equal(HttpStatusCode.NotFound,(await PostAsync("/Photographer/HinhAnh/TaiNhieu",new(){["albumId"]=_albumA.ToString(),["hinhAnhIds"]=_photoB.ToString()})).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await PostAsync("/Photographer/HinhAnh/TaiNhieu",new(){["albumId"]=_albumA.ToString()})).StatusCode);
        photo.KichThuocTep=501L*1024*1024;await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.BadRequest,(await PostAsync("/Photographer/HinhAnh/TaiNhieu",new(){["albumId"]=_albumA.ToString(),["hinhAnhIds"]=_photoA.ToString()})).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await _client.PostAsync("/Photographer/HinhAnh/TaiNhieu",new FormUrlEncodedContent(new Dictionary<string,string>{["albumId"]=_albumA.ToString(),["hinhAnhIds"]=_photoA.ToString()}))).StatusCode);
    }
    [Fact]
    public async Task AlbumDisplaysSelfieFilterAndResultsExposeOriginalDownloadControls()
    {
        var album=WebUtility.HtmlDecode(await _client.GetStringAsync($"/Photographer/Album/ChiTiet/{_albumA}"));
        Assert.Contains("Lọc ảnh bằng selfie",album);Assert.Contains("/Photographer/KhuonMat/Tim",album);Assert.Contains("name=\"selfie\"",album);
    }
    [Fact]
    public async Task R2ImageUrlsAreIssuedOnlyToOwnerWhileAlbumIsActive()
    {
        using var scope=_server.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
        var photo=await db.HinhAnhs.SingleAsync(x=>x.Id==_photoA);photo.TrangThaiNhapAnh=TrangThaiXuLy.HoanThanh;photo.DuongDanAnhNho=$"albums/{_albumA}/test.jpg";photo.DuongDanAnhXemTruoc=$"albums/{_albumA}/test-original.jpg";await db.SaveChangesAsync();
        var remote=_server.Services.GetRequiredService<TestRemotePhotos>();remote.Enabled=true;
        var thumbnail=await _client.GetAsync($"/Photographer/HinhAnh/Xem/{_photoA}?nho=true");
        Assert.Equal(HttpStatusCode.Redirect,thumbnail.StatusCode);Assert.Equal("r2.example",thumbnail.Headers.Location!.Host);
        Assert.Equal(HttpStatusCode.Redirect,(await _client.GetAsync($"/Photographer/HinhAnh/Goc/{_photoA}")).StatusCode);
        var calls=remote.Calls;
        Assert.Equal(HttpStatusCode.NotFound,(await _client.GetAsync($"/Photographer/HinhAnh/Goc/{_photoB}")).StatusCode);
        var album=await db.Albums.SingleAsync(x=>x.Id==_albumA);album.NgayHetHan=DateTime.UtcNow.AddSeconds(-1);await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.NotFound,(await _client.GetAsync($"/Photographer/HinhAnh/Xem/{_photoA}?nho=true")).StatusCode);
        Assert.Equal(calls,remote.Calls);
    }
    public sealed class TestRemotePhotos:IRemotePhotoStore
    {
        public Dictionary<string,byte[]> Objects=new();public bool FailCleanup;public int CleanupCalls;
        public Task DeleteAlbumAsync(int albumId,CancellationToken ct){CleanupCalls++;if(FailCleanup)throw new IOException("Test cleanup failure");foreach(var key in Objects.Keys.Where(k=>k.StartsWith($"albums/{albumId}/",StringComparison.Ordinal)).ToArray())Objects.Remove(key);return Task.CompletedTask;}
        public bool Enabled{get;set;}public int Calls;
        public async Task UploadAsync(string key,string path,CancellationToken ct){Objects[key]=await File.ReadAllBytesAsync(path,ct);}
        public Task<bool> DownloadAsync(string key,string path,CancellationToken ct)=>Task.FromResult(false);
        public Task<string?> GetUrlAsync(string key,string? name,CancellationToken ct){Calls++;return Task.FromResult<string?>("https://r2.example/private-image");}
        public Task DeleteAsync(string key,CancellationToken ct){Objects.Remove(key);return Task.CompletedTask;}
    }
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task FaceIndexAndSelfieSearchWorkAndRejectOtherStudio(int queryFaceCount)
    {
        using var scope = _server.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
        var photo = await db.HinhAnhs.SingleAsync(x => x.Id == _photoA); photo.TrangThaiNhapAnh = TrangThaiXuLy.HoanThanh; await db.SaveChangesAsync();
        var index = scope.ServiceProvider.GetRequiredService<FaceIndexService>();
        await index.QueueAsync(_studioA,_albumA,default);
        await Assert.ThrowsAsync<PhotographerException>(() => index.QueueAsync(_studioA,_albumA,default));
        Assert.True(await index.ProcessNextAsync(default));
        var face = await db.KhuonMatAnhs.AsNoTracking().SingleAsync();
        Assert.Equal(128,face.SoChieuVector); Assert.Equal(512,face.VectorKhuonMat.Length);
        Assert.Equal(FaceVectors.Pipeline,face.PhienBanQuyTrinh);
        Assert.Equal(TrangThaiXuLy.HoanThanh,(await db.HinhAnhs.AsNoTracking().SingleAsync(x=>x.Id==_photoA)).TrangThaiNhanDien);
        Assert.Equal(HttpStatusCode.OK,(await _client.GetAsync($"/Photographer/KhuonMat?albumId={_albumA}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await _client.GetAsync($"/Photographer/KhuonMat?albumId={_albumB}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await PostAsync($"/Photographer/KhuonMat/Quet?albumId={_albumB}")).StatusCode);
        _server.Services.GetRequiredService<TestFaceEngine>().FaceCount=queryFaceCount;
        var security = await AntiforgeryAsync();
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(security.Token),"__RequestVerificationToken");
        form.Add(new StringContent(_albumA.ToString()),"albumId"); form.Add(new StringContent("0.45"),"Nguong");form.Add(new StringContent("true"),"DongY");
        form.Add(new ByteArrayContent(new byte[]{1,2,3}),"selfie","selfie.jpg");
        using var request = new HttpRequestMessage(HttpMethod.Post,"/Photographer/KhuonMat/Tim"){Content=form};request.Headers.Add("Cookie",security.Cookie);
        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()); Assert.True(html.Contains("Tìm thấy 1 ảnh"),Regex.Match(html,"(?s)<div[^>]*class=\"validation[^>]*>.*?</div>").Value);
        Assert.DoesNotContain("VectorKhuonMat",html);
        Assert.Contains("Đã so sánh 1 khuôn mặt",html);
        Assert.Contains("Tải ảnh đã chọn (ZIP)",html);
        Assert.Contains("TaiNhieu",html);Assert.Contains("taiVe=",html);
    }
    [Fact]
    public async Task SearchExplainsWhenStoredIndexUsesAnIncompatiblePipeline()
    {
        using var scope=_server.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
        var photo=await db.HinhAnhs.SingleAsync(x=>x.Id==_photoA);photo.TrangThaiNhapAnh=TrangThaiXuLy.HoanThanh;await db.SaveChangesAsync();
        var index=scope.ServiceProvider.GetRequiredService<FaceIndexService>();await index.QueueAsync(_studioA,_albumA,default);await index.ProcessNextAsync(default);
        var face=await db.KhuonMatAnhs.SingleAsync();face.PhienBanQuyTrinh="old-pipeline";await db.SaveChangesAsync();
        var security=await AntiforgeryAsync();using var form=new MultipartFormDataContent();
        form.Add(new StringContent(security.Token),"__RequestVerificationToken");form.Add(new StringContent(_albumA.ToString()),"albumId");form.Add(new StringContent("0.45"),"Nguong");form.Add(new StringContent("true"),"DongY");form.Add(new ByteArrayContent(new byte[]{1,2,3}),"selfie","selfie.jpg");
        using var request=new HttpRequestMessage(HttpMethod.Post,"/Photographer/KhuonMat/Tim"){Content=form};request.Headers.Add("Cookie",security.Cookie);
        var response=await _client.SendAsync(request);Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        var html=WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains("Đã so sánh 0 khuôn mặt",html);Assert.Contains("Album chưa có dữ liệu khuôn mặt hợp lệ",html);
    }
    [Fact]
    public async Task FaceSearchRejectsCsrfAndRequiresConsent()
    {
        Assert.Equal(HttpStatusCode.BadRequest,(await _client.PostAsync($"/Photographer/KhuonMat/Quet?albumId={_albumA}",new FormUrlEncodedContent(new Dictionary<string,string>()))).StatusCode);
        var response=await PostAsync($"/Photographer/KhuonMat/Tim?albumId={_albumA}",new(){["Nguong"]="0.45"});
        var html=WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains("quyền sử dụng selfie",html);
        Assert.Equal(0,_server.Services.GetRequiredService<TestFaceEngine>().Calls);
    }
    [Fact]
    public async Task FaceIndexDoesNotCommitVectorsAfterAlbumDeletion()
    {
        using var scope=_server.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
        var photo=await db.HinhAnhs.SingleAsync(x=>x.Id==_photoA);photo.TrangThaiNhapAnh=TrangThaiXuLy.HoanThanh;await db.SaveChangesAsync();
        var engine=_server.Services.GetRequiredService<TestFaceEngine>();
        var index=scope.ServiceProvider.GetRequiredService<FaceIndexService>();
        await index.QueueAsync(_studioA,_albumA,default);
        engine.OnFile=()=>scope.ServiceProvider.GetRequiredService<PhotographerAlbumService>().DeleteAsync(_studioA,_albumA,default);
        await index.ProcessNextAsync(default);
        Assert.Empty(await db.KhuonMatAnhs.AsNoTracking().ToListAsync());
        Assert.Equal(TrangThaiCongViec.DaHuy,(await db.CongViecNens.AsNoTracking().SingleAsync(x=>x.LoaiCongViec==LoaiCongViec.XuLyKhuonMat)).TrangThai);
        Assert.Equal(TrangThaiAlbum.DangXoa,(await db.Albums.AsNoTracking().SingleAsync(x=>x.Id==_albumA)).TrangThai);
    }
    [Theory]
    [InlineData(0,"Không thấy khuôn mặt")]
    public async Task FaceSearchRequiresAtLeastOneFace(int count,string message)
    {
        _server.Services.GetRequiredService<TestFaceEngine>().FaceCount=count;
        var security=await AntiforgeryAsync();using var form=new MultipartFormDataContent();
        form.Add(new StringContent(security.Token),"__RequestVerificationToken");form.Add(new StringContent(_albumA.ToString()),"albumId");form.Add(new StringContent("0.45"),"Nguong");form.Add(new StringContent("true"),"DongY");form.Add(new ByteArrayContent(new byte[]{1,2,3}),"selfie","selfie.jpg");
        using var request=new HttpRequestMessage(HttpMethod.Post,"/Photographer/KhuonMat/Tim"){Content=form};request.Headers.Add("Cookie",security.Cookie);
        var response=await _client.SendAsync(request);Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        Assert.Contains(message,WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));
    }
    public sealed class TestFaceEngine:IFaceEngine
    {
        public int Calls; public int FaceCount=1; public Func<Task>? OnFile; public bool Ready => true;
        private IReadOnlyList<DetectedFace> Results(){var v=new float[128];v[0]=1;return Enumerable.Range(0,FaceCount).Select(i=>new DetectedFace(10+i*60,10,50,50,0.99f,v)).ToArray();}
        public async Task<IReadOnlyList<DetectedFace>> AnalyzeFileAsync(string path,bool detailed,CancellationToken ct){Assert.True(File.Exists(path));Calls++;if(OnFile!=null)await OnFile();return Results();}
        public Task<IReadOnlyList<DetectedFace>> AnalyzeBytesAsync(byte[] bytes,CancellationToken ct)
        {
            Calls++;
            var faces=Results().ToArray();
            // With a group query only the second face matches the indexed photo.
            if(faces.Length>1){var unrelated=new float[128];unrelated[1]=1;faces[0]=faces[0] with {Vector=unrelated};}
            return Task.FromResult<IReadOnlyList<DetectedFace>>(faces);
        }
    }
    [Fact]
    public async Task OriginalEndpointReturnsExactDriveBytesCachesAndChecksOwnershipAndExpiry()
    {
        var fake = _server.Services.GetRequiredService<FakeDrive>();
        var expected = await fake.DownloadAsync(new DriveImage("id","photo.jpg","image/jpeg",10,null,null,null,null,true), default);
        fake.Downloads = 0;
        var first = await _client.GetAsync($"/Photographer/HinhAnh/Goc/{_photoA}");
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(expected, await first.Content.ReadAsByteArrayAsync());
        Assert.Equal("image/jpeg", first.Content.Headers.ContentType?.MediaType);
        Assert.Equal(expected, await _client.GetByteArrayAsync($"/Photographer/HinhAnh/Goc/{_photoA}"));
        Assert.Equal(1, fake.Downloads);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/Photographer/HinhAnh/Goc/{_photoB}")).StatusCode);
        using var scope = _server.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
        var album = await db.Albums.SingleAsync(x => x.Id == _albumA); album.NgayHetHan = DateTime.UtcNow.AddSeconds(-1); await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/Photographer/HinhAnh/Goc/{_photoA}")).StatusCode);
        Assert.Equal(1, fake.Downloads);
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FullImagePreservesOriginalBytesAndGridFitsDisplay(bool png)
    {
        using var scope = _server.Services.CreateScope();
        var privateStorage = scope.ServiceProvider.GetRequiredService<PrivatePhotoStorage>();
        var previews = new DrivePreviewStorage(privateStorage, Microsoft.Extensions.Options.Options.Create(new GoogleDriveOptions()));
        using var bitmap = new SKBitmap(3000,2000); using var canvas = new SKCanvas(bitmap); canvas.Clear(SKColors.CornflowerBlue);
        using var encoded = bitmap.Encode(png ? SKEncodedImageFormat.Png : SKEncodedImageFormat.Jpeg,95);
        var original = encoded.ToArray();
        var saved = await previews.SaveAsync(_albumA, original, default);
        Assert.EndsWith(png ? "-original.png" : "-original.jpg", saved.Preview);
        Assert.Equal(original, await File.ReadAllBytesAsync(privateStorage.Resolve(saved.Preview)!));
        using var thumbnail = SKBitmap.Decode(privateStorage.Resolve(saved.Thumbnail)!);
        Assert.Equal(960, thumbnail.Width);
        Assert.Equal(640, thumbnail.Height);
    }
    [Fact]
    public async Task ThumbnailIsVisibleBeforeOriginalDownloadCompletes()
    {
        using var scope = _server.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
        var checkedEarly = false; Exception? earlyError = null;
        var fake = new FakeDrive { Thumbnails = true };
        fake.BeforeDownload = async () => { try {
            var photo = await db.HinhAnhs.AsNoTracking().SingleAsync(x => x.MaTepDrive == "real-file");
            Assert.Equal(TrangThaiXuLy.ChoXuLy, photo.TrangThaiNhapAnh);
            Assert.NotNull(photo.DuongDanAnhNho);
            Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"/Photographer/HinhAnh/Xem/{photo.Id}?nho=true")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"/Photographer/HinhAnh/Xem/{photo.Id}")).StatusCode);
            var progress = await _client.GetStringAsync($"/Photographer/Album/TienDo/{_albumA}");
            using var json = System.Text.Json.JsonDocument.Parse(progress);
            var url = json.RootElement.GetProperty("anh").EnumerateArray().Single(x => x.GetProperty("id").GetInt32() == photo.Id).GetProperty("url").GetString();
            Assert.NotNull(url);
            Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync(url)).StatusCode);
            checkedEarly = true; } catch (Exception ex) { earlyError = ex; throw; } };
        var storage = new DrivePreviewStorage(scope.ServiceProvider.GetRequiredService<PrivatePhotoStorage>(), Microsoft.Extensions.Options.Options.Create(new GoogleDriveOptions()));
        db.CongViecNens.Add(new CongViecNen { AlbumId = _albumA }); await db.SaveChangesAsync();
        await new DriveImportService(db, fake, storage, scope.ServiceProvider.GetRequiredService<PhotographerAlbumService>()).ProcessNextAsync(default);
        Assert.True(checkedEarly, earlyError?.ToString());
        Assert.Equal(TrangThaiCongViec.HoanThanh, (await db.CongViecNens.AsNoTracking().SingleAsync()).TrangThai);
    }
    [Fact]
    public async Task DriveImportCreatesPrivatePreviewAndGalleryWithoutFaceProcessing()
    {
        using var scope = _server.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
        var fake = new FakeDrive();
        var storage = new DrivePreviewStorage(scope.ServiceProvider.GetRequiredService<PrivatePhotoStorage>(), Microsoft.Extensions.Options.Options.Create(new GoogleDriveOptions()));
        var importer = new DriveImportService(db, fake, storage, scope.ServiceProvider.GetRequiredService<PhotographerAlbumService>());
        db.CongViecNens.Add(new CongViecNen { AlbumId = _albumA, LoaiCongViec = LoaiCongViec.NhapAnhTuDrive }); await db.SaveChangesAsync();
        Assert.True(await importer.ProcessNextAsync(default));
        var photo = await db.HinhAnhs.AsNoTracking().SingleAsync(x => x.MaTepDrive == "real-file");
        Assert.Equal(TrangThaiXuLy.HoanThanh, photo.TrangThaiNhapAnh);
        Assert.Equal(TrangThaiXuLy.ChoXuLy, photo.TrangThaiNhanDien);
        var image = await _client.GetAsync($"/Photographer/HinhAnh/Xem/{photo.Id}?nho=true");
        Assert.Equal(HttpStatusCode.OK, image.StatusCode);
        Assert.Equal("image/jpeg", image.Content.Headers.ContentType?.MediaType);
        var json = await _client.GetStringAsync($"/Photographer/Album/TienDo/{_albumA}");
        Assert.Contains("real-file.jpg", json);
        db.CongViecNens.Add(new CongViecNen { AlbumId = _albumA, LoaiCongViec = LoaiCongViec.DongBoDrive }); await db.SaveChangesAsync();
        Assert.True(await importer.ProcessNextAsync(default));
        Assert.Equal(1, fake.Downloads);
        Assert.Equal(1, await db.HinhAnhs.CountAsync(x => x.MaTepDrive == "real-file"));
        // An existing original can regenerate a missing/old grid image without downloading again.
        await db.HinhAnhs.Where(x => x.MaTepDrive == "real-file").ExecuteUpdateAsync(s => s.SetProperty(x => x.DuongDanAnhNho,(string?)null));
        db.CongViecNens.Add(new CongViecNen { AlbumId = _albumA, LoaiCongViec = LoaiCongViec.DongBoDrive }); await db.SaveChangesAsync();
        Assert.True(await importer.ProcessNextAsync(default));
        Assert.Equal(1, fake.Downloads);
        Assert.EndsWith("-grid-v4.jpg", (await db.HinhAnhs.AsNoTracking().SingleAsync(x => x.MaTepDrive == "real-file")).DuongDanAnhNho);
    }
    [Fact]
    public async Task DriveImportReportsMissingConfigurationAndDoesNotRetryForever()
    {
        using var scope = _server.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
        var client = new GoogleDriveClient(new HttpClient(), Microsoft.Extensions.Options.Options.Create(new GoogleDriveOptions()));
        var storage = new DrivePreviewStorage(scope.ServiceProvider.GetRequiredService<PrivatePhotoStorage>(), Microsoft.Extensions.Options.Options.Create(new GoogleDriveOptions()));
        db.CongViecNens.Add(new CongViecNen { AlbumId = _albumA }); await db.SaveChangesAsync();
        var importer = new DriveImportService(db, client, storage, scope.ServiceProvider.GetRequiredService<PhotographerAlbumService>());
        await importer.ProcessNextAsync(default);
        var job = await db.CongViecNens.AsNoTracking().SingleAsync();
        Assert.Equal(TrangThaiCongViec.ThatBai, job.TrangThai);
        Assert.Equal("DRIVE_NOT_CONFIGURED", job.MaLoi);
        Assert.False(await importer.ProcessNextAsync(default));
    }
    [Fact]
    public async Task DriveImportHonorsPhotoCapAndRejectsInvalidImage()
    {
        using var scope = _server.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
        var plan = await db.GoiDichVus.SingleAsync(); plan.SoAnhToiDaMoiAlbum = 1;
        db.CongViecNens.Add(new CongViecNen { AlbumId = _albumA }); await db.SaveChangesAsync();
        var fake = new FakeDrive();
        var storage = new DrivePreviewStorage(scope.ServiceProvider.GetRequiredService<PrivatePhotoStorage>(), Microsoft.Extensions.Options.Options.Create(new GoogleDriveOptions()));
        await new DriveImportService(db, fake, storage, scope.ServiceProvider.GetRequiredService<PhotographerAlbumService>()).ProcessNextAsync(default);
        Assert.Equal(0, fake.Downloads);
        Assert.Contains("giới hạn", (await db.CongViecNens.AsNoTracking().SingleAsync()).NoiDungLoi);
        await Assert.ThrowsAsync<DriveException>(() => storage.SaveAsync(_albumA, new byte[]{1,2,3}, default));
    }
    private sealed class FakeDrive : IGoogleDriveClient
    {
        public int Downloads;
        public bool Thumbnails;
        public Func<Task>? BeforeDownload;
        public Task<byte[]?> DownloadThumbnailAsync(DriveImage file, CancellationToken ct)
        {
            if (!Thumbnails) return Task.FromResult<byte[]?>(null);
            using var bitmap = new SKBitmap(30,20); using var canvas = new SKCanvas(bitmap); canvas.Clear(SKColors.Green);
            using var data = bitmap.Encode(SKEncodedImageFormat.Jpeg,90); return Task.FromResult<byte[]?>(data.ToArray());
        }
        public string? FolderError;
        public int FolderChecks;
        public string? LastResourceKey;
        public Task CheckFolderAsync(string id, string? key, CancellationToken ct)
        {
            FolderChecks++; LastResourceKey = key;
            if (FolderError != null) throw new DriveException(FolderError, "Test Drive failure");
            return Task.CompletedTask;
        }
        public Task<DrivePage> ListAsync(string id, string? key, string? token, CancellationToken ct) => Task.FromResult(token == null
            ? new DrivePage(Array.Empty<DriveImage>(), "second-page")
            : new DrivePage(new[]{new DriveImage("real-file", "real-file.jpg", "image/jpeg", 100, null, "v1", "checksum", DateTime.UtcNow, true)}, null));
        public async Task<byte[]> DownloadAsync(DriveImage file, CancellationToken ct)
        {
            if (BeforeDownload != null) await BeforeDownload();
            Downloads++; using var bitmap = new SKBitmap(30,20); using var canvas = new SKCanvas(bitmap); canvas.Clear(SKColors.Green);
            using var data = bitmap.Encode(SKEncodedImageFormat.Jpeg,90); return data.ToArray();
        }
    }
    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(_root);
        _connection = new SqliteConnection("Data Source=:memory:"); await _connection.OpenAsync();
        _server = new TestServer(new WebHostBuilder().UseContentRoot(_root).UseEnvironment("Testing").ConfigureServices(services => {
            services.AddLogging(); services.AddDataProtection().UseEphemeralDataProtectionProvider();
            services.AddSignalR();
            services.AddDbContext<UngDungDbContext>(options => options.UseSqlite(_connection));
            services.AddControllersWithViews().AddApplicationPart(typeof(EventPhotoFinder.Controllers.HomeController).Assembly);
            services.Configure<PhotographerOptions>(o => { o.DataRoot = "App_Data"; o.PublicBaseUrl = "https://photos.example.test"; });
            services.AddSingleton<TestRemotePhotos>(); services.AddSingleton<IRemotePhotoStore>(sp => sp.GetRequiredService<TestRemotePhotos>());
            services.AddSingleton<FakeDrive>(); services.AddSingleton<IGoogleDriveClient>(sp => sp.GetRequiredService<FakeDrive>()); services.AddScoped<DriveOriginalService>(); services.AddScoped<DisplayPhotoService>();
            services.AddSingleton<TestFaceEngine>(); services.AddSingleton<IFaceEngine>(sp => sp.GetRequiredService<TestFaceEngine>()); services.AddScoped<FaceIndexService>(); services.Configure<FaceRecognitionOptions>(o => o.AutoScan = false);
            services.AddScoped<PhotographerAlbumService>(); services.AddScoped<ShareLinkService>(); services.AddSingleton<PrivatePhotoStorage>();
            services.AddScoped<PlanRegistrationService>();
            services.AddScoped<EventPhotoFinder.Services.Sharing.SharedAlbumAccess>();
            services.AddSingleton<PhotoResultStore>();
            services.AddScoped<StorageQuotaService>();
            services.AddRateLimiter(EventPhotoFinder.Services.AccountRateLimits.Configure);
            services.AddRateLimiter(o=>{o.RejectionStatusCode=429;o.AddPolicy("visitor-actions",context=>System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter("test",_=>new System.Threading.RateLimiting.FixedWindowRateLimiterOptions{PermitLimit=10,Window=TimeSpan.FromMinutes(1),QueueLimit=0}));});
            services.AddAuthentication("Test").AddScheme<AuthenticationSchemeOptions, TestAuthHandler>("Test", _ => {}).AddCookie(CookieAuthenticationDefaults.AuthenticationScheme);
            services.AddAuthorization(o => {o.AddPolicy("ChiThoAnh", p => p.RequireAuthenticatedUser().RequireRole("ThoAnh"));o.AddPolicy("ChiQuanTriVien",p=>p.RequireAuthenticatedUser().RequireRole("QuanTriVien"));});
        }).Configure(app => {
            app.Use(async(context,next)=>{EventPhotoFinder.Services.ResponseSecurity.Apply(context);await next();});
            app.UseRouting(); app.UseRateLimiter(); app.UseAuthentication(); app.UseAuthorization();
            app.UseEndpoints(endpoints => {
                endpoints.MapHub<EventPhotoFinder.Hubs.DriveFolderHub>("/hubs/drive-folder");
                endpoints.MapHub<EventPhotoFinder.Hubs.ProcessingHub>("/hubs/processing");
                endpoints.MapControllerRoute("areas", "{area:exists}/{controller=BangDieuKhien}/{action=Index}/{id?}");
            });
            app.UseEndpoints(endpoints => endpoints.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}"));
        }));
        _client = _server.CreateClient();
        using var scope = _server.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>(); await db.Database.EnsureCreatedAsync();
        var hasher = new Microsoft.AspNetCore.Identity.PasswordHasher<NguoiDung>();
        var userA = new NguoiDung { Id = 1, HoTen = "Studio A", Email = "a@example.test", VaiTro = VaiTroNguoiDung.ThoAnh };
        userA.MatKhauMaHoa = hasher.HashPassword(userA, "original-password-123");
        var userB = new NguoiDung { Id = 2, HoTen = "Studio B", Email = "b@example.test", VaiTro = VaiTroNguoiDung.ThoAnh, MatKhauMaHoa = "unused" };
        var a = new Studio { TenStudio = "Studio A", NguoiDung = userA };
        var b = new Studio { TenStudio = "Studio B", NguoiDung = userB };
        var plan = new GoiDichVu { TenGoi = "Studio", SoAlbumToiDaMoiThang = 3, SoAnhToiDaMoiAlbum = 100, SoNgayLuuToiDa = 30, ChoPhepTimKhuonMat = true };
        db.AddRange(a, b, plan); await db.SaveChangesAsync(); _studioA = a.Id; _studioB = b.Id;
        db.DangKyGois.Add(new DangKyGoi { StudioId = a.Id, GoiDichVuId = plan.Id, NgayBatDau = DateTime.UtcNow.AddDays(-1), NgayHetHan = DateTime.UtcNow.AddDays(60) });
        var albumA = NewAlbum(a.Id, "Album A"); var albumB = NewAlbum(b.Id, "Album B");
        scope.ServiceProvider.GetRequiredService<ShareLinkService>().Rotate(albumA); scope.ServiceProvider.GetRequiredService<ShareLinkService>().Rotate(albumB);
        db.AddRange(albumA, albumB); await db.SaveChangesAsync(); _albumA = albumA.Id; _albumB = albumB.Id;
        var photoA = new HinhAnh { AlbumId = albumA.Id, TenTepGoc = "a.jpg", LoaiTep = "image/jpeg", MaTepDrive = "photo-a", TrangThaiNhapAnh = TrangThaiXuLy.ThatBai };
        var photoB = new HinhAnh { AlbumId = albumB.Id, TenTepGoc = "b.jpg", LoaiTep = "image/jpeg", MaTepDrive = "photo-b", TrangThaiNhapAnh = TrangThaiXuLy.HoanThanh };
        db.AddRange(photoA, photoB); await db.SaveChangesAsync(); _photoA = photoA.Id; _photoB = photoB.Id;
    }
    private static Album NewAlbum(int studioId, string title) => new() { StudioId = studioId, TenAlbum = title, LinkThuMucDrive = "https://drive.google.com/drive/folders/test", MaThuMucDrive = "test", NgayDienRa = DateTime.UtcNow, NgayHetHan = DateTime.UtcNow.AddDays(7), MaChiaSeMaHoa = Guid.NewGuid().ToString("N"), TrangThai = TrangThaiAlbum.SanSang };
    private static AlbumVM ValidForm() => new() { TenAlbum = "New event", NgayDienRa = PhotographerUi.HomNay, NgayHetHan = PhotographerUi.HomNay.AddDays(6), LinkThuMucDrive = "https://drive.google.com/drive/folders/new-folder?resourcekey=0-abc", ChoPhepTaiAnh = true };
    public async Task DisposeAsync()
    {
        _client.Dispose(); _server.Dispose(); await _connection.DisposeAsync();
        // Temporary roots may already have been removed by test-host cleanup.
        try { if (Directory.Exists(_root)) Directory.Delete(_root, true); }
        catch (DirectoryNotFoundException) { }
    }
    private async Task<(string Token, string Cookie)> AntiforgeryAsync()
    {
        var response = await _client.GetAsync("/Photographer/Album/TaoMoi"); var html = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var token = WebUtility.HtmlDecode(Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
        Assert.NotEmpty(token);
        return (token, string.Join("; ", response.Headers.GetValues("Set-Cookie").Select(x => x.Split(';')[0])));
    }
    private async Task<HttpResponseMessage> PostAsync(string path, Dictionary<string,string>? values = null)
    {
        var security = await AntiforgeryAsync(); values ??= new(); values["__RequestVerificationToken"] = security.Token;
        var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = new FormUrlEncodedContent(values) };
        request.Headers.Add("Cookie", security.Cookie); return await _client.SendAsync(request);
    }
    [Fact] public async Task AllViewsRenderWithRealRoutesAndForms()
    {
        var paths = new[] { "BangDieuKhien", "Album", "Album/TaoMoi", $"Album/ChiTiet/{_albumA}", $"Album/ChinhSua/{_albumA}", $"Album/ChiaSe/{_albumA}", $"Album/Xoa/{_albumA}", $"HinhAnh?albumId={_albumA}", "Studio", "TaiKhoan/DoiMatKhau", "GoiDichVu", "CongViec" };
        foreach (var path in paths) { var response = await _client.GetAsync("/Photographer/" + path); Assert.True(response.StatusCode == HttpStatusCode.OK, path + ": " + await response.Content.ReadAsStringAsync()); }
        var dashboard = await _client.GetStringAsync("/Photographer/BangDieuKhien"); Assert.Contains("/Photographer/Album/TaoMoi", dashboard); Assert.DoesNotContain("Album B", dashboard);
    }
    [Fact] public async Task OtherStudioCannotReadOrMutateAlbumOrPhotos()
    {
        foreach(var path in new[] { $"Album/ChiTiet/{_albumB}", $"Album/ChinhSua/{_albumB}", $"Album/ChiaSe/{_albumB}", $"Album/MaQr/{_albumB}", $"Album/TienDo/{_albumB}", $"Album/Xoa/{_albumB}", $"HinhAnh?albumId={_albumB}", $"HinhAnh/Xem/{_photoB}", $"CongViec?albumId={_albumB}" })
            Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/Photographer/" + path)).StatusCode);
        foreach(var path in new[] { $"Album/DongBo/{_albumB}", $"Album/DoiLink/{_albumB}", $"Album/ChonAnhBia/{_albumB}", $"Album/Xoa/{_albumB}", $"Album/ChinhSua/{_albumB}", $"HinhAnh/ThuLai/{_photoB}" })
            Assert.Equal(HttpStatusCode.NotFound, (await PostAsync("/Photographer/" + path)).StatusCode);
    }
    [Fact] public async Task MutationWithoutAntiforgeryFails()
        => Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsync($"/Photographer/Album/Xoa/{_albumA}", new FormUrlEncodedContent(new Dictionary<string,string>()))).StatusCode);
    [Fact] public async Task CreateIsAtomicAndQuotaIsEnforced()
    {
        using var scope = _server.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>(); var service = scope.ServiceProvider.GetRequiredService<PhotographerAlbumService>();
        var id = await service.CreateAsync(_studioA, ValidForm(), default);
        Assert.Single(await db.CongViecNens.Where(x => x.AlbumId == id).ToListAsync());
        Assert.Equal("0-abc", (await db.Albums.FindAsync(id))!.KhoaTaiNguyenDrive);
        await service.CreateAsync(_studioA, ValidForm(), default);
        await Assert.ThrowsAsync<PhotographerException>(() => service.CreateAsync(_studioA, ValidForm(), default));
        Assert.Equal(3, await db.Albums.CountAsync(x => x.StudioId == _studioA));
        Assert.Equal(2, await db.CongViecNens.CountAsync());
    }
    [Fact] public async Task FutureDisabledAndExpiredPlansCannotCreate()
    {
        using var scope = _server.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>(); var service = scope.ServiceProvider.GetRequiredService<PhotographerAlbumService>();
        var sub = await db.DangKyGois.Include(x => x.GoiDichVu).SingleAsync(); sub.NgayBatDau = DateTime.UtcNow.AddDays(2); await db.SaveChangesAsync();
        await Assert.ThrowsAsync<PhotographerException>(() => service.CreateAsync(_studioA, ValidForm(), default));
        sub.NgayBatDau = DateTime.UtcNow.AddDays(-2); sub.GoiDichVu.DangHoatDong = false; await db.SaveChangesAsync();
        await Assert.ThrowsAsync<PhotographerException>(() => service.CreateAsync(_studioA, ValidForm(), default));
    }
    [Fact] public async Task DuplicateSyncDoesNotAddAnotherJob()
    {
        using var scope = _server.Services.CreateScope(); var service = scope.ServiceProvider.GetRequiredService<PhotographerAlbumService>(); var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
        await service.QueueSyncAsync(_studioA, _albumA, default);
        await Assert.ThrowsAsync<PhotographerException>(() => service.QueueSyncAsync(_studioA, _albumA, default));
        Assert.Single(await db.CongViecNens.ToListAsync());
    }
    [Fact] public async Task RetryUsesImportJobAndKeepsAttemptLimit()
    {
        using var scope = _server.Services.CreateScope(); var service = scope.ServiceProvider.GetRequiredService<PhotographerAlbumService>(); var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
        var job = new CongViecNen { AlbumId = _albumA, HinhAnhId = _photoA, LoaiCongViec = LoaiCongViec.NhapAnhTuDrive, TrangThai = TrangThaiCongViec.ThatBai, SoLanThu = 2 };
        db.Add(job); await db.SaveChangesAsync(); await service.RetryPhotoAsync(_studioA, _photoA, default);
        Assert.Equal(2, job.SoLanThu); Assert.Equal(TrangThaiCongViec.ChoXuLy, job.TrangThai); Assert.Single(await db.CongViecNens.ToListAsync());
        job.TrangThai = TrangThaiCongViec.ThatBai; job.SoLanThu = 3; await db.SaveChangesAsync();
        await Assert.ThrowsAsync<PhotographerException>(() => service.RetryPhotoAsync(_studioA, _photoA, default));
    }
    [Fact] public async Task ExpiryBlocksMediaQrAndMutations()
    {
        using var scope = _server.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>(); var album = await db.Albums.FindAsync(_albumA); album!.NgayHetHan = DateTime.UtcNow.AddDays(-1); await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/Photographer/Album/MaQr/{_albumA}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/Photographer/HinhAnh/Xem/{_photoA}")).StatusCode);
        var service = scope.ServiceProvider.GetRequiredService<PhotographerAlbumService>();
        await Assert.ThrowsAsync<PhotographerException>(() => service.QueueSyncAsync(_studioA, _albumA, default));
        await Assert.ThrowsAsync<PhotographerException>(() => service.RotateAsync(_studioA, _albumA, default));
        await Assert.ThrowsAsync<PhotographerException>(() => service.RetryPhotoAsync(_studioA, _photoA, default));
    }
    [Fact] public async Task DeleteRevokesShareCancelsJobsAndIsIdempotent()
    {
        using var scope = _server.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>(); var service = scope.ServiceProvider.GetRequiredService<PhotographerAlbumService>();
        await service.QueueSyncAsync(_studioA, _albumA, default); await service.DeleteAsync(_studioA, _albumA, default); await service.DeleteAsync(_studioA, _albumA, default);
        var album = await db.Albums.FindAsync(_albumA); Assert.Equal(TrangThaiAlbum.DangXoa, album!.TrangThai); Assert.Null(album.MaChiaSeBaoVe);
        Assert.Single(await db.CongViecNens.Where(x => x.LoaiCongViec == LoaiCongViec.DonDepAlbum).ToListAsync());
        Assert.Equal(TrangThaiCongViec.DaHuy, (await db.CongViecNens.FirstAsync(x => x.LoaiCongViec == LoaiCongViec.DongBoDrive)).TrangThai);
        Assert.Equal("test", album.MaThuMucDrive); Assert.True(await db.HinhAnhs.AnyAsync(x => x.Id == _photoA));
    }
    [Fact] public async Task ShareIsRecoverableAndQrIsPng()
    {
        using var scope = _server.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>(); var links = scope.ServiceProvider.GetRequiredService<ShareLinkService>(); var album = await db.Albums.FindAsync(_albumA);
        var oldLink = links.GetLink(album!); Assert.StartsWith("https://photos.example.test/a/", oldLink);
        await scope.ServiceProvider.GetRequiredService<PhotographerAlbumService>().RotateAsync(_studioA, _albumA, default); Assert.NotEqual(oldLink, links.GetLink(album!));
        var response = await _client.GetAsync($"/Photographer/Album/MaQr/{_albumA}"); Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var bytes = await response.Content.ReadAsByteArrayAsync(); Assert.Equal(new byte[]{137,80,78,71}, bytes.Take(4));
    }
    [Fact] public async Task LogoDecodedAndReencodedAndPathTraversalRejected()
    {
        using var scope = _server.Services.CreateScope(); var storage = scope.ServiceProvider.GetRequiredService<PrivatePhotoStorage>();
        Assert.Null(storage.Resolve("../secret.txt")); Assert.Null(storage.Resolve(Path.Combine(_root,"outside.png")));
        using var bitmap = new SKBitmap(64,64); bitmap.Erase(SKColors.ForestGreen); using var data = bitmap.Encode(SKEncodedImageFormat.Png,100); using var stream = new MemoryStream(data.ToArray());
        var upload = new FormFile(stream,0,stream.Length,"Logo","logo.png"); var relative = await storage.SaveLogoAsync(_studioA,upload,default);
        Assert.True(File.Exists(storage.Resolve(relative))); using var result = SKBitmap.Decode(storage.Resolve(relative)); Assert.Equal(64,result.Width);
        using var invalid = new MemoryStream("<svg>not a png</svg>"u8.ToArray());
        await Assert.ThrowsAsync<PhotographerException>(() => storage.SaveLogoAsync(_studioA,new FormFile(invalid,0,invalid.Length,"Logo","fake.png"),default));
    }
    [Fact] public async Task LockedAndStaleSessionsCannotAccessWorkspace()
    {
        using var scope = _server.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>(); var user = await db.NguoiDungs.FindAsync(1); user!.PhienBanXacThuc++; await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.Redirect,(await _client.GetAsync("/Photographer/Album")).StatusCode);
        user.PhienBanXacThuc = 1; user.DangHoatDong = false; await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.Redirect,(await _client.GetAsync("/Photographer/Album")).StatusCode);
    }
    [Fact] public async Task EditingExpiryAndPasswordDoesNotChangeDrive()
    {
        using var scope = _server.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>(); var service = scope.ServiceProvider.GetRequiredService<PhotographerAlbumService>();
        var form = ValidForm(); form.MatKhauAlbum = "album-secret"; form.NgayHetHan = PhotographerUi.HomNay.AddDays(10);
        await service.EditAsync(_studioA, _albumA, form, default);
        var album = await db.Albums.FindAsync(_albumA);
        Assert.Equal("test", album!.MaThuMucDrive); Assert.Equal(PhotographerUi.CuoiNgayUtc(form.NgayHetHan), album.NgayHetHan);
        Assert.NotEqual(form.MatKhauAlbum, album.MatKhauAlbumMaHoa);
        form.MatKhauAlbum = null; form.XoaMatKhau = true; await service.EditAsync(_studioA, _albumA, form, default); Assert.Null(album.MatKhauAlbumMaHoa);
        form.NgayHetHan = PhotographerUi.HomNay.AddDays(31); await Assert.ThrowsAsync<PhotographerException>(() => service.EditAsync(_studioA, _albumA, form, default));
    }
    [Fact] public async Task CoverCannotUseAnotherAlbumsPhoto()
    {
        using var scope = _server.Services.CreateScope(); var service = scope.ServiceProvider.GetRequiredService<PhotographerAlbumService>();
        await Assert.ThrowsAsync<PhotographerException>(() => service.SetCoverAsync(_studioA, _albumA, _photoB, default));
    }
    [Fact] public async Task ChangePasswordRequiresOldPasswordAndRevokesSessions()
    {
        var path = "/Photographer/TaiKhoan/DoiMatKhau";
        var bad = await PostAsync(path, new() { ["MatKhauHienTai"] = "wrong", ["MatKhauMoi"] = "new-password-456", ["XacNhanMatKhau"] = "new-password-456" });
        Assert.Equal(HttpStatusCode.OK, bad.StatusCode);
        var good = await PostAsync(path, new() { ["MatKhauHienTai"] = "original-password-123", ["MatKhauMoi"] = "new-password-456", ["XacNhanMatKhau"] = "new-password-456" });
        Assert.Equal(HttpStatusCode.Redirect, good.StatusCode);
        using var scope = _server.Services.CreateScope(); var user = await scope.ServiceProvider.GetRequiredService<UngDungDbContext>().NguoiDungs.FindAsync(1);
        Assert.Equal(2, user!.PhienBanXacThuc);
        var hasher = new Microsoft.AspNetCore.Identity.PasswordHasher<NguoiDung>();
        Assert.NotEqual(Microsoft.AspNetCore.Identity.PasswordVerificationResult.Failed, hasher.VerifyHashedPassword(user, user.MatKhauMaHoa, "new-password-456"));
        Assert.Equal(HttpStatusCode.Redirect, (await _client.GetAsync("/Photographer/Album")).StatusCode);
    }
    [Fact] public async Task RetryJobIsScopedAndDoesNotResetAttempts()
    {
        long id;
        using(var scope = _server.Services.CreateScope()) {
            var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
            var job = new CongViecNen { AlbumId = _albumA, LoaiCongViec = LoaiCongViec.NhapAnhTuDrive, TrangThai = TrangThaiCongViec.ThatBai, SoLanThu = 2 };
            var other = new CongViecNen { AlbumId = _albumB, LoaiCongViec = LoaiCongViec.NhapAnhTuDrive, TrangThai = TrangThaiCongViec.ThatBai };
            db.AddRange(job,other); await db.SaveChangesAsync(); id = job.Id;
            Assert.Equal(HttpStatusCode.NotFound,(await PostAsync($"/Photographer/CongViec/ThuLai/{other.Id}")).StatusCode);
        }
        Assert.Equal(HttpStatusCode.Redirect,(await PostAsync($"/Photographer/CongViec/ThuLai/{id}")).StatusCode);
        using var verify = _server.Services.CreateScope(); var saved = await verify.ServiceProvider.GetRequiredService<UngDungDbContext>().CongViecNens.FindAsync(id);
        Assert.Equal(2,saved!.SoLanThu); Assert.Equal(TrangThaiCongViec.ChoXuLy,saved.TrangThai);
    }
    [Fact] public async Task OversizedLogoIsRejectedBeforeDecode()
    {
        using var scope = _server.Services.CreateScope(); var storage = scope.ServiceProvider.GetRequiredService<PrivatePhotoStorage>();
        using var stream = new MemoryStream(new byte[2*1024*1024+1]);
        await Assert.ThrowsAsync<PhotographerException>(() => storage.SaveLogoAsync(_studioA,new FormFile(stream,0,stream.Length,"Logo","large.png"),default));
    }
    [Fact] public async Task PaginationClampsAndPreservesFilters()
    {
        var response = await _client.GetAsync("/Photographer/Album?timKiem=Album%20A&trang=999999999");
        Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        var html = await response.Content.ReadAsStringAsync(); Assert.Contains("Album A",html); Assert.DoesNotContain("Album B",html);
        Assert.Contains("/Photographer/Album/ChiTiet/" + _albumA,html);
    }
    [Theory]
    [InlineData("https://drive.google.com/drive/folders/abc",true)]
    [InlineData("https://drive.google.com/drive/u/0/folders/abc?resourcekey=0-123",true)]
    [InlineData("https://drive.google.com.evil.test/drive/folders/abc",false)]
    [InlineData("https://drive.google.com:8443/drive/folders/abc",false)]
    [InlineData("https://user@drive.google.com/drive/folders/abc",false)]
    [InlineData("https://drive.google.com/file/d/abc/view",false)]
    [InlineData("http://drive.google.com/drive/folders/abc",false)]
    public void DriveLinksAreStrictlyValidated(string url,bool valid) => Assert.Equal(valid,ShareLinkService.TryParseDrive(url,out _,out _));
}
public sealed class TestAuthHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options,logger,encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync() => Task.FromResult(Request.Headers.ContainsKey("X-Anonymous") ? AuthenticateResult.NoResult() : AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity(new[]{new Claim(ClaimTypes.NameIdentifier,Request.Headers["X-TestUserId"].FirstOrDefault() ?? "1"),new Claim(ClaimTypes.Name,"Studio A"),new Claim(ClaimTypes.Role,Request.Headers.ContainsKey("X-TestAdmin")?"QuanTriVien":"ThoAnh"),new Claim("AuthVersion","1")},"Test")),"Test")));
}

















