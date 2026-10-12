using EventPhotoFinder.Services.FaceRecognition;
using Xunit;
namespace EventPhotoFinder.Tests;
public sealed class FaceVectorTests
{
    [Fact] public void GroupSearchMatchesAnyFaceAndRejectsUnrelatedOrInvalidVectors()
    {
        var a=new float[128];a[0]=1;
        var b=new float[128];b[1]=1;
        var unrelated=new float[128];unrelated[2]=1;
        DetectedFace Face(float[] vector)=>new(0,0,50,50,.99f,vector);
        var group=new[]{Face(a),Face(b)};
        Assert.Equal(1,FaceVectors.BestCosine(group,FaceVectors.Encode(a)));
        Assert.Equal(1,FaceVectors.BestCosine(group,FaceVectors.Encode(b)));
        Assert.Equal(0,FaceVectors.BestCosine(group,FaceVectors.Encode(unrelated)));
        Assert.Equal(-1,FaceVectors.BestCosine(group,new byte[3]));
        Assert.Equal(-1,FaceVectors.BestCosine(Array.Empty<DetectedFace>(),FaceVectors.Encode(a)));
    }
    [Fact] public void CosineHandlesSameDifferentAndInvalidVectors()
    {
        var a=new float[128];a[0]=1;var b=new float[128];b[1]=1;
        Assert.Equal(1,FaceVectors.Cosine(a,FaceVectors.Encode(a)));
        Assert.Equal(0,FaceVectors.Cosine(a,FaceVectors.Encode(b)));
        Assert.Equal(-1,FaceVectors.Cosine(a,new byte[3]));
        b[1]=float.NaN;Assert.Equal(-1,FaceVectors.Cosine(a,FaceVectors.Encode(b)));
        Assert.Equal(-1,FaceVectors.Cosine(new float[128],FaceVectors.Encode(a)));
    }
}
