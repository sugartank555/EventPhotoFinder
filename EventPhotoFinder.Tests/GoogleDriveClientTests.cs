using System.Net;
using System.Text;
using EventPhotoFinder.Services.GoogleDrive;
using Microsoft.Extensions.Options;
using Xunit;
namespace EventPhotoFinder.Tests;
public class GoogleDriveClientTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DownloadChecksSourceChecksumBeforePublishingVersion(bool matching)
    {
        var bytes=new byte[]{1,2,3,4};
        var client=new GoogleDriveClient(new HttpClient(new Handler(_=>{
            var content=new ByteArrayContent(bytes);content.Headers.ContentType=new System.Net.Http.Headers.MediaTypeHeaderValue("image/jpeg");
            return new HttpResponseMessage(HttpStatusCode.OK){Content=content};
        })),Microsoft.Extensions.Options.Options.Create(new GoogleDriveOptions{ApiKey="test-secret"}));
        var checksum=matching?Convert.ToHexString(System.Security.Cryptography.MD5.HashData(bytes)):new string('0',32);
        var file=new DriveImage("id","photo.jpg","image/jpeg",4,null,"v1",checksum,null,true);
        if(matching)Assert.Equal(bytes,await client.DownloadAsync(file,default));
        else{var error=await Assert.ThrowsAsync<DriveException>(()=>client.DownloadAsync(file,default));Assert.Equal("DRIVE_SOURCE_CHANGED",error.Code);Assert.True(error.Transient);}
    }
    [Fact]
    public async Task ApiAccessFailureFallsBackToPublicOriginalWithoutForwardingApiKey()
    {
        var hosts = new List<string>();
        var bytes = new byte[] { 1, 2, 3, 4 };
        var client = new GoogleDriveClient(new HttpClient(new Handler(request =>
        {
            hosts.Add(request.RequestUri!.Host);
            if (request.RequestUri.Host == "www.googleapis.com")
                return new HttpResponseMessage(HttpStatusCode.Forbidden) { Content = new StringContent("{}") };
            Assert.Equal("drive.usercontent.google.com", request.RequestUri.Host);
            Assert.DoesNotContain("api-secret", request.RequestUri.AbsoluteUri);
            Assert.False(request.Headers.Contains("X-Goog-Api-Key"));
            Assert.False(request.Headers.Contains("X-Goog-Drive-Resource-Keys"));
            Assert.Contains("resourcekey=file-key", request.RequestUri.Query);
            var content = new ByteArrayContent(bytes);
            content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/jpeg");
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        })), Microsoft.Extensions.Options.Options.Create(new GoogleDriveOptions { ApiKey = "api-secret" }));
        Assert.Equal(bytes, await client.DownloadAsync(new DriveImage("image", "photo.jpg", "image/jpeg", 4, "file-key", null, null, null, true), default));
        Assert.Equal(new[] { "www.googleapis.com", "drive.usercontent.google.com" }, hosts);
    }

    [Fact]
    public async Task PublicFallbackRejectsRedirectOutsideGoogleWithoutRequestingIt()
    {
        var requests = 0;
        var client = new GoogleDriveClient(new HttpClient(new Handler(request =>
        {
            requests++;
            if (request.RequestUri!.Host == "www.googleapis.com")
                return new HttpResponseMessage(HttpStatusCode.Forbidden) { Content = new StringContent("{}") };
            var response = new HttpResponseMessage(HttpStatusCode.Redirect);
            response.Headers.Location = new Uri("https://private.example/secret");
            return response;
        })), Microsoft.Extensions.Options.Options.Create(new GoogleDriveOptions { ApiKey = "api-secret" }));
        var error = await Assert.ThrowsAsync<DriveException>(() => client.DownloadAsync(new DriveImage("image", "photo.jpg", "image/jpeg", 4, null, null, null, null, true), default));
        Assert.Equal("DRIVE_ACCESS", error.Code);
        Assert.Equal(2, requests);
    }

    [Theory]
    [InlineData("text/html", 100, "IMAGE_TYPE")]
    [InlineData("image/jpeg", 201L * 1024 * 1024, "IMAGE_TOO_LARGE")]
    public async Task PublicFallbackKeepsMimeAndSizeValidation(string mime, long length, string code)
    {
        var client = new GoogleDriveClient(new HttpClient(new Handler(request =>
        {
            if (request.RequestUri!.Host == "www.googleapis.com")
                return new HttpResponseMessage(HttpStatusCode.Forbidden) { Content = new StringContent("{}") };
            var content = new ByteArrayContent(new byte[] { 1 });
            content.Headers.ContentLength = length;
            content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(mime);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        })), Microsoft.Extensions.Options.Options.Create(new GoogleDriveOptions { ApiKey = "api-secret" }));
        var error = await Assert.ThrowsAsync<DriveException>(() => client.DownloadAsync(new DriveImage("image", "photo.jpg", "image/jpeg", 4, null, null, null, null, true), default));
        Assert.Equal(code, error.Code);
    }

    [Theory]
    [InlineData("downloadQuotaExceeded", "DRIVE_DOWNLOAD_QUOTA", false)]
    [InlineData("dailyLimitExceeded", "DRIVE_DAILY_QUOTA", false)]
    [InlineData("quotaExceeded", "DRIVE_QUOTA", true)]
    [InlineData("userRateLimitExceeded", "DRIVE_QUOTA", true)]
    [InlineData("insufficientFilePermissions", "DRIVE_FILE_PERMISSION", false)]
    public async Task Download403DistinguishesQuotaFromFilePermissions(string reason, string code, bool transient)
    {
        var requests = 0;
        var client = new GoogleDriveClient(new HttpClient(new Handler(_ => {
            requests++;
            return new HttpResponseMessage(HttpStatusCode.Forbidden) {
            Content = new StringContent("{\"error\":{\"errors\":[{\"reason\":\"" + reason + "\"}],\"message\":\"private-secret\"}}", Encoding.UTF8, "application/json")
        }; })), Microsoft.Extensions.Options.Options.Create(new GoogleDriveOptions { ApiKey = "private-secret" }));
        var error = await Assert.ThrowsAsync<DriveException>(() => client.DownloadAsync(new DriveImage("image", "photo.jpg", "image/jpeg", 100, null, null, null, null, true), default));
        Assert.Equal(code, error.Code);
        Assert.Equal(transient, error.Transient);
        Assert.DoesNotContain("private-secret", error.Message);
        Assert.Equal(1, requests);
    }

    [Fact]
    public async Task UsesResourceKeyAndPaginatesWithoutPuttingApiKeyInUrl()
    {
        var handler = new Handler(request => {
            Assert.Equal("www.googleapis.com", request.RequestUri!.Host);
            Assert.DoesNotContain("test-secret", request.RequestUri.ToString());
            Assert.Equal("test-secret", request.Headers.GetValues("X-Goog-Api-Key").Single());
            Assert.Equal("folder/resource", request.Headers.GetValues("X-Goog-Drive-Resource-Keys").Single());
            Assert.Contains("pageToken=next%2Bpage", request.RequestUri.OriginalString);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"files\":[{\"id\":\"img\",\"name\":\"a.jpg\",\"mimeType\":\"image/jpeg\",\"size\":\"25\",\"resourceKey\":\"file-key\",\"capabilities\":{\"canDownload\":false}}],\"nextPageToken\":\"last\"}", Encoding.UTF8, "application/json") };
        });
        var client = new GoogleDriveClient(new HttpClient(handler), Microsoft.Extensions.Options.Options.Create(new GoogleDriveOptions { ApiKey = "test-secret" }));
        var page = await client.ListAsync("folder", "resource", "next+page", default);
        Assert.Equal("last", page.NextPageToken);
        Assert.Equal("file-key", page.Images.Single().ResourceKey);
        var error = await Assert.ThrowsAsync<DriveException>(() => client.DownloadAsync(page.Images.Single(), default));
        Assert.Equal("DRIVE_DOWNLOAD_DISABLED", error.Code);
    }
    [Theory]
    [InlineData(403, "DRIVE_ACCESS", false)]
    [InlineData(429, "DRIVE_QUOTA", true)]
    [InlineData(503, "DRIVE_QUOTA", true)]
    public async Task MapsDriveErrorsToSafeActionableMessages(int status, string code, bool transient)
    {
        var client = new GoogleDriveClient(new HttpClient(new Handler(_ => new HttpResponseMessage((HttpStatusCode)status) { Content = new StringContent("private details") })), Microsoft.Extensions.Options.Options.Create(new GoogleDriveOptions { ApiKey = "test-secret" }));
        var error = await Assert.ThrowsAsync<DriveException>(() => client.CheckFolderAsync("folder", null, default));
        Assert.Equal(code, error.Code); Assert.Equal(transient, error.Transient); Assert.DoesNotContain("private details", error.Message);
    }
    [Theory]
    [InlineData("API_KEY_IP_ADDRESS_BLOCKED","DRIVE_KEY_IP_BLOCKED")]
    [InlineData("API_KEY_HTTP_REFERRER_BLOCKED","DRIVE_KEY_REFERRER_BLOCKED")]
    [InlineData("API_KEY_SERVICE_BLOCKED","DRIVE_KEY_SERVICE_BLOCKED")]
    public async Task ServerKeyRestrictionsAreNotMisreportedAsFolderPermission(string reason,string code)
    {
        var client=new GoogleDriveClient(new HttpClient(new Handler(_=>new HttpResponseMessage(HttpStatusCode.Forbidden){Content=new StringContent("{\"error\":{\"details\":[{\"reason\":\""+reason+"\"}],\"message\":\"private-secret\"}}",Encoding.UTF8,"application/json")})),Microsoft.Extensions.Options.Options.Create(new GoogleDriveOptions{ApiKey="private-secret"}));
        var error=await Assert.ThrowsAsync<DriveException>(()=>client.CheckFolderAsync("folder",null,default));Assert.Equal(code,error.Code);Assert.False(error.Transient);Assert.DoesNotContain("private-secret",error.Message);
    }
    [Theory]
    [InlineData("https://evil.example/photo")]
    [InlineData("http://lh3.googleusercontent.com/photo")]
    [InlineData("https://lh3.googleusercontent.com.evil.example/photo")]
    [InlineData("https://localhost/photo")]
    public async Task ThumbnailRejectsUntrustedUrlsWithoutSendingRequests(string url)
    {
        var client = new GoogleDriveClient(new HttpClient(new Handler(_ => throw new Exception("Must not send"))), Microsoft.Extensions.Options.Options.Create(new GoogleDriveOptions { ApiKey = "secret" }));
        var file = new DriveImage("id", "test.jpg", "image/jpeg", 5, null, "1", null, null, true, url);
        Assert.Null(await client.DownloadThumbnailAsync(file, default));
    }
    [Fact]
    public async Task ThumbnailDoesNotForwardCredentialsAndFallsBackWhenExpired()
    {
        var client = new GoogleDriveClient(new HttpClient(new Handler(request => {
            Assert.False(request.Headers.Contains("X-Goog-Api-Key"));
            Assert.False(request.Headers.Contains("X-Goog-Drive-Resource-Keys"));
            return new HttpResponseMessage(HttpStatusCode.Forbidden);
        })), Microsoft.Extensions.Options.Options.Create(new GoogleDriveOptions { ApiKey = "secret" }));
        var file = new DriveImage("id", "test.jpg", "image/jpeg", 5, "resource", "1", null, null, true, "https://lh3.googleusercontent.com/photo");
        Assert.Null(await client.DownloadThumbnailAsync(file, default));
    }
    [Fact]
    public async Task DefaultLimitAccepts200MbSourceAndStillRejectsOversizedSource()
    {
        var requests = 0;
        var client = new GoogleDriveClient(new HttpClient(new Handler(_ => {
            requests++;
            var content = new ByteArrayContent(new byte[] { 1,2,3 });
            content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/jpeg");
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        })), Microsoft.Extensions.Options.Options.Create(new GoogleDriveOptions { ApiKey = "secret" }));
        var file = new DriveImage("id", "photo.jpg", "image/jpeg", 200L*1024*1024, null, "1", null, null, true);
        Assert.Equal(3, (await client.DownloadAsync(file, default)).Length);
        var error = await Assert.ThrowsAsync<DriveException>(() => client.DownloadAsync(file with { Size = 201L*1024*1024 }, default));
        Assert.Equal("IMAGE_TOO_LARGE", error.Code);
        Assert.Equal(1, requests);
    }
    [Fact]
    public async Task RejectsOversizedResponseHeaderAndUnknownLengthStream()
    {
        var file = new DriveImage("id", "image.jpg", "image/jpeg", 0, null, null, null, null, true);
        var headerClient = new GoogleDriveClient(new HttpClient(new Handler(_ => {
            var content = new ByteArrayContent(new byte[]{1});
            content.Headers.ContentLength = 201L * 1024 * 1024;
            content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/jpeg");
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        })), Microsoft.Extensions.Options.Options.Create(new GoogleDriveOptions { ApiKey = "secret" }));
        Assert.Equal("IMAGE_TOO_LARGE", (await Assert.ThrowsAsync<DriveException>(() => headerClient.DownloadAsync(file,default))).Code);
        var streamClient = new GoogleDriveClient(new HttpClient(new Handler(_ => {
            var content = new UnknownLengthContent();
            content.Headers.ContentLength = null;
            content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/jpeg");
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        })), Microsoft.Extensions.Options.Options.Create(new GoogleDriveOptions { ApiKey = "secret", MaxFileMegabytes = 1 }));
        Assert.Equal("IMAGE_TOO_LARGE", (await Assert.ThrowsAsync<DriveException>(() => streamClient.DownloadAsync(file,default))).Code);
    }
    private sealed class UnknownLengthContent : HttpContent
    {
        protected override bool TryComputeLength(out long length) { length = 0; return false; }
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => stream.WriteAsync(new byte[1024*1024+1]).AsTask();
    }
    private sealed class Handler(Func<HttpRequestMessage,HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) => Task.FromResult(respond(request));
    }
}






