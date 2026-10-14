using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using EventPhotoFinder.Services.Storage;
using Xunit;

namespace EventPhotoFinder.Tests;

public sealed class R2AlbumDeletionTests
{
    private static R2PhotoStore Store(IAmazonS3 client)=>new(Microsoft.Extensions.Options.Options.Create(new R2Options {
        Enabled=true,AccountId=new string('a',32),BucketName="test-bucket",AccessKeyId="test-key",SecretAccessKey="test-secret"
    }),client);

    [Fact]
    public async Task PrefixDeletionHandlesMultipleBatchesAndDoesNotTouchOtherAlbumsOrLogos()
    {
        var client=new S3DeletionClient();var proxy=client;
        for(var i=0;i<2501;i++)proxy.Objects.Add($"eventphotofinder/albums/7/display/{i}.jpg");
        proxy.Objects.Add("eventphotofinder/albums/70/keep.jpg");proxy.Objects.Add("eventphotofinder/logos/7/keep.png");
        using var store=Store(client);await store.DeleteAlbumAsync(7,default);
        Assert.Equal(3,proxy.DeleteCalls);Assert.Equal(2,proxy.Objects.Count);
        Assert.Contains("eventphotofinder/albums/70/keep.jpg",proxy.Objects);Assert.Contains("eventphotofinder/logos/7/keep.png",proxy.Objects);
        await store.DeleteAlbumAsync(7,default);Assert.Equal(3,proxy.DeleteCalls);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(()=>store.DeleteAlbumAsync(0,default));
    }

    [Fact]
    public async Task PartialDeleteFailureIsNotReportedAsSuccess()
    {
        var client=new S3DeletionClient();var proxy=client;
        proxy.Objects.Add("eventphotofinder/albums/7/file.jpg");proxy.Fail=true;
        using var store=Store(client);await Assert.ThrowsAsync<IOException>(()=>store.DeleteAlbumAsync(7,default));Assert.Single(proxy.Objects);
    }

    [Fact]
    public async Task UnexpectedObjectOutsidePrefixIsNeverDeleted()
    {
        var client=new S3DeletionClient();var proxy=client;proxy.InjectOutside=true;
        using var store=Store(client);await Assert.ThrowsAsync<IOException>(()=>store.DeleteAlbumAsync(7,default));Assert.Equal(0,proxy.DeleteCalls);
    }

    public sealed class S3DeletionClient:AmazonS3Client
    {
        public S3DeletionClient():base(new AnonymousAWSCredentials(),new AmazonS3Config{RegionEndpoint=Amazon.RegionEndpoint.USEast1}) { }
        public HashSet<string> Objects=new();public int DeleteCalls;public bool Fail;public bool InjectOutside;
        public override Task<ListObjectsV2Response> ListObjectsV2Async(ListObjectsV2Request request,CancellationToken ct=default)
        {
            Assert.Equal("eventphotofinder/albums/7/",request.Prefix);
            var selected=Objects.Where(k=>k.StartsWith(request.Prefix,StringComparison.Ordinal)).OrderBy(k=>k).Take(1000).Select(k=>new S3Object{Key=k}).ToList();
            if(InjectOutside)selected.Add(new S3Object{Key="eventphotofinder/albums/70/foreign.jpg"});
            return Task.FromResult(new ListObjectsV2Response{S3Objects=selected});
        }
        public override Task<DeleteObjectsResponse> DeleteObjectsAsync(DeleteObjectsRequest request,CancellationToken ct=default)
        {
            DeleteCalls++;Assert.InRange(request.Objects.Count,1,1000);
            Assert.All(request.Objects,k=>Assert.StartsWith("eventphotofinder/albums/7/",k.Key));
            if(Fail)return Task.FromResult(new DeleteObjectsResponse{DeleteErrors=new List<DeleteError>{new(){Key=request.Objects[0].Key,Code="AccessDenied"}}});
            foreach(var key in request.Objects)Objects.Remove(key.Key);
            return Task.FromResult(new DeleteObjectsResponse());
        }
    }
}
