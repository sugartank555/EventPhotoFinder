using EventPhotoFinder.Services.Storage;
using EventPhotoFinder.Services.Photographer;
using EventPhotoFinder.Options;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;
namespace EventPhotoFinder.Tests;
public sealed class R2StorageTests
{
    [Fact] public async Task ConfiguredButDisabledR2DoesNotPretendToFinishCloudDeletion()
    {
        var root=Path.Combine(Path.GetTempPath(),"epf-r2-test-"+Guid.NewGuid().ToString("N"));
        using var remote=new R2PhotoStore(Microsoft.Extensions.Options.Options.Create(new R2Options{Enabled=false,AccountId=new string('a',32)}));
        var storage=new PrivatePhotoStorage(new TestEnvironment{ContentRootPath=root},Microsoft.Extensions.Options.Options.Create(new PhotographerOptions()),NullLogger<PrivatePhotoStorage>.Instance,remote);
        try {
            await storage.WriteAsync("albums/7/original.jpg",new byte[]{1},default);
            await Assert.ThrowsAsync<IOException>(()=>storage.DeleteAlbumAsync(7,default));
            Assert.True(File.Exists(storage.Resolve("albums/7/original.jpg")));
        }
        finally{if(Directory.Exists(root))Directory.Delete(root,true);}
    }
    [Fact] public async Task ConcurrentReadersDownloadOneRemoteObject()
    {
        var root=Path.Combine(Path.GetTempPath(),"epf-r2-test-"+Guid.NewGuid().ToString("N"));
        var remote=new FakeRemote();var storage=new PrivatePhotoStorage(new TestEnvironment{ContentRootPath=root},Microsoft.Extensions.Options.Options.Create(new PhotographerOptions()),NullLogger<PrivatePhotoStorage>.Instance,remote);
        try {
            var key="albums/7/originals/shared.png"; var bytes=new byte[]{1,2,3}; remote.Objects[key]=bytes;
            var paths=await Task.WhenAll(Enumerable.Range(0,16).Select(_=>storage.GetLocalPathAsync(key,default)));
            Assert.Equal(1,remote.Downloads); Assert.All(paths,p=>Assert.Equal(paths[0],p)); Assert.Equal(bytes,await File.ReadAllBytesAsync(paths[0]!));
        }
        finally{if(Directory.Exists(root))Directory.Delete(root,true);}
    }
    [Fact] public async Task RemoteWriteRestoresCacheWithoutChangingBytesAndDeletesBothCopies()
    {
        var root=Path.Combine(Path.GetTempPath(),"epf-r2-test-"+Guid.NewGuid().ToString("N"));
        var remote=new FakeRemote();var storage=new PrivatePhotoStorage(new TestEnvironment{ContentRootPath=root},Microsoft.Extensions.Options.Options.Create(new PhotographerOptions()),NullLogger<PrivatePhotoStorage>.Instance,remote);
        try
        {
            var key="albums/7/originals/test.png";var bytes=new byte[]{1,2,3,4};
            await storage.WriteAsync(key,bytes,default);Assert.Equal(bytes,remote.Objects[key]);
            var local=storage.Resolve(key)!;storage.EvictLocalPath(local);Assert.False(File.Exists(local));
            Assert.Equal("https://r2.example/private",await storage.GetRemoteUrlAsync(key,null,default));
            var restored=await storage.GetLocalPathAsync(key,default);Assert.Equal(bytes,await File.ReadAllBytesAsync(restored!));
            await storage.DeleteAsync(key);Assert.False(File.Exists(local));Assert.Empty(remote.Objects);
            Assert.Null(await storage.GetRemoteUrlAsync("../private.png",null,default));
        }
        finally{if(Directory.Exists(root))Directory.Delete(root,true);}
    }
    [Theory]
    [InlineData("../secret.png")]
    [InlineData("albums/../secret.png")]
    [InlineData("albums\\7\\a.png")]
    [InlineData("face-models/sface.onnx")]
    [InlineData("albums//a.png")]
    public void R2ObjectKeysRejectTraversalAndNonImageNamespaces(string path)
    {
        using var store=new R2PhotoStore(Microsoft.Extensions.Options.Options.Create(new R2Options()));
        Assert.Throws<InvalidOperationException>(()=>store.ObjectKey(path));
        Assert.Equal("eventphotofinder/albums/7/a.png",store.ObjectKey("albums/7/a.png"));
    }
    [Fact] public async Task FailedRemoteWriteDoesNotPublishLocalFile()
    {
        var root=Path.Combine(Path.GetTempPath(),"epf-r2-test-"+Guid.NewGuid().ToString("N"));
        var remote=new FakeRemote{Fail=true};var storage=new PrivatePhotoStorage(new TestEnvironment{ContentRootPath=root},Microsoft.Extensions.Options.Options.Create(new PhotographerOptions()),NullLogger<PrivatePhotoStorage>.Instance,remote);
        try{await Assert.ThrowsAsync<IOException>(()=>storage.WriteAsync("albums/1/test.jpg",new byte[]{1},default));Assert.False(File.Exists(storage.Resolve("albums/1/test.jpg")));Assert.Empty(Directory.GetFiles(storage.RootPath,"*.tmp",SearchOption.AllDirectories));}
        finally{if(Directory.Exists(root))Directory.Delete(root,true);}
    }
    private sealed class FakeRemote:IRemotePhotoStore
    {
        public Task DeleteAlbumAsync(int albumId,CancellationToken ct){if(Fail)throw new IOException("Test failure");foreach(var key in Objects.Keys.Where(k=>k.StartsWith($"albums/{albumId}/",StringComparison.Ordinal)).ToArray())Objects.Remove(key);return Task.CompletedTask;}
        public bool Enabled=>true;public bool Fail;public int Downloads;public Dictionary<string,byte[]> Objects=new();
        public async Task UploadAsync(string key,string path,CancellationToken ct){if(Fail)throw new IOException("Test failure");Objects[key]=await File.ReadAllBytesAsync(path,ct);}
        public async Task<bool> DownloadAsync(string key,string path,CancellationToken ct){Downloads++;await Task.Delay(20,ct);if(!Objects.TryGetValue(key,out var bytes))return false;Directory.CreateDirectory(Path.GetDirectoryName(path)!);await File.WriteAllBytesAsync(path,bytes,ct);return true;}
        public Task<string?> GetUrlAsync(string key,string? name,CancellationToken ct)=>Task.FromResult(Objects.ContainsKey(key)?"https://r2.example/private":null);
        public Task DeleteAsync(string key,CancellationToken ct){Objects.Remove(key);return Task.CompletedTask;}
    }
    private sealed class TestEnvironment:IWebHostEnvironment
    {
        public string ApplicationName{get;set;}="Test";public string EnvironmentName{get;set;}="Test";public string ContentRootPath{get;set;}="";
        public string WebRootPath{get;set;}="";public IFileProvider ContentRootFileProvider{get;set;}=new NullFileProvider();public IFileProvider WebRootFileProvider{get;set;}=new NullFileProvider();
    }
}
