using EventPhotoFinder.Services.FaceRecognition;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace EventPhotoFinder.Tests;

public class SelfieAnalysisTests
{
    private sealed class CapturingEngine(bool fail = false) : IFaceEngine
    {
        public bool Ready => true;
        public byte[]? Received;
        public readonly float[] Vector = Enumerable.Repeat(1f, 128).ToArray();
        public Task<IReadOnlyList<DetectedFace>> AnalyzeBytesAsync(byte[] bytes, CancellationToken ct)
        {
            Received = bytes;
            Assert.Equal(new byte[] { 1, 2, 3 }, bytes);
            if (fail) throw new FaceException("Invalid image");
            return Task.FromResult<IReadOnlyList<DetectedFace>>(new[] { new DetectedFace(0, 0, 1, 1, 1, Vector) });
        }
        public Task<IReadOnlyList<DetectedFace>> AnalyzeFileAsync(string path, bool detailed, CancellationToken ct) => throw new NotSupportedException();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task QueryBytesAreClearedOnSuccessAndFailureAndVectorsAfterUse(bool fail)
    {
        using var input = new MemoryStream(new byte[] { 1, 2, 3 });
        var file = new FormFile(input, 0, input.Length, "selfie", "face.jpg");
        var engine = new CapturingEngine(fail);
        if (fail) await Assert.ThrowsAsync<FaceException>(() => SelfieAnalysis.CreateAsync(file, engine, default));
        else
        {
            using (var analysis = await SelfieAnalysis.CreateAsync(file, engine, default))
                Assert.All(analysis.Faces[0].Vector, value => Assert.Equal(1f, value));
            Assert.All(engine.Vector, value => Assert.Equal(0f, value));
        }
        Assert.NotNull(engine.Received);
        Assert.All(engine.Received, value => Assert.Equal((byte)0, value));
    }

    [Fact]
    public async Task OversizedUploadIsRejectedBeforeAnalysis()
    {
        using var input = new MemoryStream();
        var engine = new CapturingEngine();
        var file = new FormFile(input, 0, SelfieAnalysis.MaxBytes + 1, "selfie", "face.jpg");
        await Assert.ThrowsAsync<FaceException>(() => SelfieAnalysis.CreateAsync(file, engine, default));
        Assert.Null(engine.Received);
    }
}
