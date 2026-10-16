using EventPhotoFinder.Data;
using EventPhotoFinder.Models.Enums;
using EventPhotoFinder.Services.GoogleDrive;
using EventPhotoFinder.Services.Photographer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EventPhotoFinder.Tests;

public sealed partial class PhotographerTests
{
    [Fact]
    public async Task ChildFolderSelectionValidatesMembershipAndKeepsReturnedResourceKeys()
    {
        var drive = new FolderSelectionDrive();
        var sources = await DriveFolderSelection.ResolveAsync(drive, FolderSelectionDrive.ParentLink, false, ["child-b", "child-a", "child-a"], default);
        Assert.Equal(2, sources.Count);
        Assert.Equal("child-key", sources.Single(f => f.Id == "child-a").ResourceKey);
        await Assert.ThrowsAsync<PhotographerException>(() => DriveFolderSelection.ResolveAsync(drive, FolderSelectionDrive.ParentLink, true, ["unrelated-folder"], default));
        await Assert.ThrowsAsync<PhotographerException>(() => DriveFolderSelection.ResolveAsync(drive, FolderSelectionDrive.ParentLink, false, [], default));
        Assert.Single(await DriveFolderSelection.ResolveAsync(drive, FolderSelectionDrive.ParentLink, true, [], default));
    }

    [Theory]
    [InlineData(10, 3)]
    [InlineData(2, 2)]
    public async Task SelectedChildFoldersPersistAndSyncWithoutOtherFoldersDuplicatesOrQuotaBypass(int cap, int expected)
    {
        await ConfigurePlanAsync(p => p.SoAnhToiDaMoiAlbum = cap);
        var drive = new FolderSelectionDrive();
        using var scope = _server.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<PhotographerAlbumService>();
        var form = ValidForm(); form.LinkThuMucDrive = FolderSelectionDrive.ParentLink;
        form.IncludeDriveRoot = false; form.SelectedDriveFolderIds = ["child-a", "child-b"];
        form.VerifiedDriveFolders = await DriveFolderSelection.ResolveAsync(drive, form.LinkThuMucDrive, false, form.SelectedDriveFolderIds, default);
        var albumId = await service.CreateAsync(_studioA, form, default);
        db.ChangeTracker.Clear();
        var album = await db.Albums.AsNoTracking().SingleAsync(a => a.Id == albumId);
        Assert.Equal(2, DriveFolderSelection.Sources(album).Count);
        var previews = new DrivePreviewStorage(scope.ServiceProvider.GetRequiredService<PrivatePhotoStorage>(), Microsoft.Extensions.Options.Options.Create(new GoogleDriveOptions()));
        var importer = new DriveImportService(db, drive, previews, service);
        await importer.ProcessNextAsync(default);
        var photos = await db.HinhAnhs.AsNoTracking().Where(p => p.AlbumId == albumId).ToListAsync();
        Assert.Equal(expected, photos.Count);
        Assert.All(photos, p => Assert.Equal(TrangThaiXuLy.HoanThanh, p.TrangThaiNhapAnh));
        Assert.Single(photos, p => p.MaTepDrive == "shared-image");
        Assert.DoesNotContain("parent", drive.ListedSources);
        Assert.DoesNotContain("unselected", drive.ListedSources);
        await service.QueueSyncAsync(_studioA, albumId, default);
        await importer.ProcessNextAsync(default);
        Assert.Equal(expected, await db.HinhAnhs.CountAsync(p => p.AlbumId == albumId));
        Assert.Equal(expected, drive.Images.Downloads);
    }

    private sealed class FolderSelectionDrive : IGoogleDriveClient
    {
        public const string ParentLink = "https://drive.google.com/drive/folders/parent";
        public FakeDrive Images { get; } = new();
        public List<string> ListedSources { get; } = [];
        public Task CheckFolderAsync(string id, string? key, CancellationToken ct) => Task.CompletedTask;
        public Task<DriveFolderPage> ListFoldersAsync(string id, string? key, string? token, CancellationToken ct) => Task.FromResult(token == null
            ? new DriveFolderPage([new("child-a", "Máy A", "child-key"), new("unselected", "Không chọn", null)], "next")
            : new DriveFolderPage([new("child-b", "Máy B", null)], null));
        public Task<DrivePage> ListAsync(string id, string? key, string? token, CancellationToken ct)
        {
            ListedSources.Add(id);
            return Task.FromResult(new DrivePage([Image("shared-image"), Image(id + "-image")], null));
        }
        public Task<byte[]> DownloadAsync(DriveImage file, CancellationToken ct) => Images.DownloadAsync(file, ct);
        private static DriveImage Image(string id) => new(id, id + ".jpg", "image/jpeg", 100, null, "v1", null, null, true);
    }

    [Fact]
    public async Task NestedFolderSelectionVerifiesEveryAncestorAndRejectsForgedPaths()
    {
        var drive = new NestedSelectionDrive();
        var sources = await DriveFolderSelection.ResolveAsync(drive, FolderSelectionDrive.ParentLink, false, ["leaf"], default, ["parent/child/deep/leaf"]);
        Assert.Equal("leaf", Assert.Single(sources).Id);
        Assert.Equal("leaf-key", sources[0].ResourceKey);
        Assert.Equal(new[] { "parent", "child", "deep" }, drive.Reads);
        Assert.Equal(new string?[] { null, "child-key", "deep-key" }, drive.Keys);
        await Assert.ThrowsAsync<PhotographerException>(() => DriveFolderSelection.ResolveAsync(drive, FolderSelectionDrive.ParentLink, false, ["leaf"], default, ["parent/unrelated/leaf"]));
        await Assert.ThrowsAsync<PhotographerException>(() => DriveFolderSelection.ResolveAsync(drive, FolderSelectionDrive.ParentLink, false, ["leaf"], default, ["different/child/leaf"]));
        await Assert.ThrowsAsync<PhotographerException>(() => DriveFolderSelection.ResolveAsync(drive, FolderSelectionDrive.ParentLink, false, ["leaf"], default, ["parent/child/parent/leaf"]));
        await Assert.ThrowsAsync<PhotographerException>(() => DriveFolderSelection.ResolveAsync(drive, FolderSelectionDrive.ParentLink, false, ["leaf"], default));
    }

    private sealed class NestedSelectionDrive : IGoogleDriveClient
    {
        public List<string> Reads { get; } = [];
        public List<string?> Keys { get; } = [];
        public Task CheckFolderAsync(string id, string? key, CancellationToken ct) => Task.CompletedTask;
        public Task<DriveFolderPage> ListFoldersAsync(string id, string? key, string? token, CancellationToken ct)
        {
            Reads.Add(id); Keys.Add(key);
            DriveFolder[] folders = id switch {
                "parent" => [new("child", "SOCIAL", "child-key")],
                "child" => [new("deep", "Máy A", "deep-key")],
                "deep" => [new("leaf", "Ảnh cuối", "leaf-key")], _ => [] };
            return Task.FromResult(new DriveFolderPage(folders, null));
        }
        public Task<DrivePage> ListAsync(string id, string? key, string? token, CancellationToken ct) => Task.FromResult(new DrivePage([], null));
        public Task<byte[]> DownloadAsync(DriveImage file, CancellationToken ct) => throw new NotSupportedException();
    }
}
