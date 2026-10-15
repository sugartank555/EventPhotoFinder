using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using EventPhotoFinder.Services.Storage;
using Xunit;

namespace EventPhotoFinder.Tests;

public class R2StorageListingTests
{
    [Fact]
    public async Task ReconciliationListingFollowsContinuationAndKeepsExactAlbumPrefix()
    {
        using var client=new ListingClient();using var store=Store(client);
        var files=await store.ListAsync("albums/7/",default);
        Assert.Equal(2,client.Calls);Assert.Equal(2,files.Count);Assert.Equal(300,files.Sum(x=>x.Bytes));
        Assert.All(files,x=>Assert.StartsWith("albums/7/",x.Path));
    }
    [Theory]
    [InlineData(true,false)]
    [InlineData(false,true)]
    public async Task ForeignObjectsAndUnknownSizesFailReconciliation(bool foreign,bool missingSize)
    {
        using var client=new ListingClient{Foreign=foreign,MissingSize=missingSize};using var store=Store(client);
        await Assert.ThrowsAsync<IOException>(()=>store.ListAsync("albums/7/",default));
    }
    private static R2PhotoStore Store(IAmazonS3 client)=>new(Microsoft.Extensions.Options.Options.Create(new R2Options{Enabled=true,AccountId=new string('a',32),BucketName="test-bucket",AccessKeyId="test",SecretAccessKey="test",KeyPrefix="isolated-vps"}),client);
    private sealed class ListingClient:AmazonS3Client
    {
        public int Calls;public bool Foreign,MissingSize;
        public ListingClient():base(new AnonymousAWSCredentials(),new AmazonS3Config{RegionEndpoint=Amazon.RegionEndpoint.USEast1}){}
        public override Task<ListObjectsV2Response> ListObjectsV2Async(ListObjectsV2Request request,CancellationToken ct=default)
        {
            Assert.Equal("isolated-vps/albums/7/",request.Prefix);Calls++;
            var first=request.ContinuationToken==null;
            return Task.FromResult(new ListObjectsV2Response{IsTruncated=first,NextContinuationToken=first?"next":null,
                S3Objects=[new(){Key=Foreign?"isolated-vps/albums/70/other.jpg":request.Prefix+(first?"one.jpg":"two.jpg"),Size=MissingSize?null:first?100:200}]});
        }
    }
}
