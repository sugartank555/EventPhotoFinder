using System.Net;
using EventPhotoFinder.Services.GoogleDrive;
using Microsoft.AspNetCore.WebUtilities;
using Xunit;

namespace EventPhotoFinder.Tests;

public sealed class DriveFolderApiTests
{
    [Fact]
    public async Task FolderListingUsesParentOnlyAndPreservesPaginationAndChildResourceKeys()
    {
        var calls = 0;
        var http = new HttpClient(new FolderHandler(request =>
        {
            calls++;
            Assert.Equal("www.googleapis.com", request.RequestUri!.Host);
            var query = QueryHelpers.ParseQuery(request.RequestUri.Query);
            Assert.Equal("'parent' in parents and trashed = false and mimeType = 'application/vnd.google-apps.folder'", query["q"].ToString());
            Assert.Equal("opaque+/=token", query["pageToken"].ToString());
            Assert.Equal("parent/parent-key", request.Headers.GetValues("X-Goog-Drive-Resource-Keys").Single());
            return new(HttpStatusCode.OK) { Content = new StringContent("""{"nextPageToken":"next-page","files":[{"id":"child","name":"Máy A","resourceKey":"child-key"}]}""") };
        }));
        var client = new GoogleDriveClient(http, Microsoft.Extensions.Options.Options.Create(new GoogleDriveOptions { ApiKey = "test-key" }));
        var page = await client.ListFoldersAsync("parent", "parent-key", "opaque+/=token", default);
        Assert.Equal("child-key", Assert.Single(page.Folders).ResourceKey);
        Assert.Equal("next-page", page.NextPageToken);
        var error = await Assert.ThrowsAsync<DriveException>(() => client.ListFoldersAsync("parent' or x", null, null, default));
        Assert.Equal("DRIVE_BAD_ID", error.Code);
        Assert.Equal(1, calls);
    }

    private sealed class FolderHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) => Task.FromResult(respond(request));
    }
}
