using EventPhotoFinder.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EventPhotoFinder.Tests;

public sealed partial class PhotographerTests
{
    [Theory]
    [InlineData(true, false, true)]
    [InlineData(false, false, false)]
    [InlineData(true, true, false)]
    public async Task SharedAlbumUsesCoverBackgroundOnlyWhenVisitorCanViewIt(bool all, bool password, bool visible)
    {
        var path = await PrepareSharedAsync(all: all, password: password);
        using (var scope = _server.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
            (await db.Albums.SingleAsync(a => a.Id == _albumA)).AnhBiaId = _photoA;
            await db.SaveChangesAsync();
        }
        var html = await _client.GetStringAsync(path);
        Assert.Equal(visible, html.Contains("class=\"shared-cover-background\""));
        Assert.Equal(visible, html.Contains("has-cover"));
        if (visible) Assert.Contains($"src=\"{path}/anh/{_photoA}?", html);
    }

    [Fact]
    public async Task SharedAlbumWithoutCoverKeepsPlainHeading()
    {
        var path = await PrepareSharedAsync();
        var html = await _client.GetStringAsync(path);
        Assert.Contains("Album A", html);
        Assert.DoesNotContain("class=\"shared-cover-background\"", html);
        Assert.DoesNotContain("has-cover", html);
    }
}
