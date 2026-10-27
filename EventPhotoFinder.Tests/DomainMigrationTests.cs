using EventPhotoFinder.Options;
using EventPhotoFinder.Services;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace EventPhotoFinder.Tests;

public sealed class DomainMigrationTests
{
    private static PhotographerOptions Options() => new()
    {
        PublicBaseUrl = "https://cdshot.id.vn",
        RedirectFromHosts = ["dope.id.vn", "www.cdshot.id.vn"]
    };

    [Theory]
    [InlineData("GET", "dope.id.vn")]
    [InlineData("HEAD", "DOPE.ID.VN")]
    [InlineData("GET", "www.cdshot.id.vn")]
    public void RedirectKeepsAlbumPathAndQueryOnConfiguredDomain(string method, string host)
    {
        var request = new DefaultHttpContext().Request;
        request.Method = method;
        request.Host = new HostString(host);
        request.PathBase = "/gallery";
        request.Path = "/a/event-2026";
        request.QueryString = new QueryString("?filtered=true&page=2");
        Assert.Equal("https://cdshot.id.vn/gallery/a/event-2026?filtered=true&page=2",
            PublicWebsite.RedirectLocation(request, Options()));
    }

    [Theory]
    [InlineData("GET", "cdshot.id.vn")]
    [InlineData("GET", "dope.id.vn.attacker.test")]
    [InlineData("POST", "dope.id.vn")]
    public void CanonicalHostUnknownHostAndPostAreNotRedirected(string method, string host)
    {
        var request = new DefaultHttpContext().Request;
        request.Method = method;
        request.Host = new HostString(host);
        Assert.Null(PublicWebsite.RedirectLocation(request, Options()));
    }

    [Fact]
    public void RedirectIsDisabledUntilExplicitlyConfiguredAndRequiresValidHttpsOrigin()
    {
        var request = new DefaultHttpContext().Request;
        request.Method = "GET";
        request.Host = new HostString("dope.id.vn");
        var options = Options();
        options.RedirectFromHosts = [];
        Assert.Null(PublicWebsite.RedirectLocation(request, options));
        options = Options();
        options.PublicBaseUrl = "http://cdshot.id.vn";
        Assert.Null(PublicWebsite.RedirectLocation(request, options));
        options.PublicBaseUrl = "https://cdshot.id.vn/path";
        Assert.Null(PublicWebsite.RedirectLocation(request, options));
    }
}
