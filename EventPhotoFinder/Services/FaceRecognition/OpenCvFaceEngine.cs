using OpenCvSharp.Dnn;
using System.Runtime.InteropServices;
using OpenCvSharp;
using SkiaSharp;
namespace EventPhotoFinder.Services.FaceRecognition;
public sealed class FaceRecognitionOptions
{
    public string ModelDirectory { get; set; } = "App_Data/face-models";
    public bool AutoScan { get; set; } = true;
    public float MatchThreshold { get; set; } = 0.45f;
}
public sealed record DetectedFace(float X, float Y, float Width, float Height, float Confidence, float[] Vector);
public interface IFaceEngine
{
    bool Ready { get; }
    Task<IReadOnlyList<DetectedFace>> AnalyzeFileAsync(string path, bool detailed, CancellationToken ct);
    Task<IReadOnlyList<DetectedFace>> AnalyzeBytesAsync(byte[] bytes, CancellationToken ct);
}
public sealed class FaceException(string message) : Exception(message);
public static class FaceVectors
{
    public const string Model = "SFace";
    public const string Version = "2021dec-fp32";
    public const string Pipeline = "yunet2023-tiles2048-align5-v1";
    public static byte[] Encode(float[] vector) { var bytes = new byte[vector.Length * sizeof(float)]; Buffer.BlockCopy(vector,0,bytes,0,bytes.Length); return bytes; }
    public static float BestCosine(IReadOnlyList<DetectedFace> queries, byte[] candidate)
    {
        var best = -1f;
        foreach (var face in queries) best = Math.Max(best, Cosine(face.Vector, candidate));
        return best;
    }
    public static float Cosine(float[] query, byte[] candidate)
    {
        if (candidate.Length != query.Length * sizeof(float) || query.Length != 128) return -1;
        double dot=0,a=0,b=0;
        for(int i=0;i<query.Length;i++) { var value=BitConverter.ToSingle(candidate,i*4); if(!float.IsFinite(value) || !float.IsFinite(query[i])) return -1; dot+=query[i]*value;a+=query[i]*query[i];b+=value*value; }
        return a>0 && b>0 ? (float)(dot/Math.Sqrt(a*b)) : -1;
    }
}
public sealed class OpenCvFaceEngine(IWebHostEnvironment environment, Microsoft.Extensions.Options.IOptions<FaceRecognitionOptions> options) : IFaceEngine, IDisposable
{
    private readonly SemaphoreSlim _gate=new(1);
    private FaceDetectorYN? _detector; private Size _detectorSize; private Net? _recognizer;
    private string Root => Path.GetFullPath(options.Value.ModelDirectory,environment.ContentRootPath);
    public bool Ready => File.Exists(Path.Combine(Root,"yunet.onnx")) && File.Exists(Path.Combine(Root,"sface.onnx"));
    public async Task<IReadOnlyList<DetectedFace>> AnalyzeFileAsync(string path,bool detailed,CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try { using var codec=SKCodec.Create(path); Validate(codec,40_000_000); using var image=Cv2.ImRead(path,ImreadModes.Color); return Analyze(image,detailed,ct); }
        finally { _gate.Release(); }
    }
    public async Task<IReadOnlyList<DetectedFace>> AnalyzeBytesAsync(byte[] bytes,CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            using var data=SKData.CreateCopy(bytes); using var codec=SKCodec.Create(data);Validate(codec,40_000_000);
            using var image=Cv2.ImDecode(bytes,ImreadModes.Color);
            var faces=Analyze(image,true,ct);
            if(faces.Count>0) return faces;
            // Tight crops can put facial landmarks against the image boundary. Add context
            // only when detection failed; keep the same recognition model and threshold.
            var scale=Math.Min(1d,2048d/Math.Max(image.Width,image.Height));
            using var context=new Mat();
            Cv2.Resize(image,context,new Size(Math.Max(1,(int)(image.Width*scale)),Math.Max(1,(int)(image.Height*scale))));
            var margin=Math.Max(32,(int)(Math.Max(context.Width,context.Height)*0.25));
            using var padded=new Mat();
            Cv2.CopyMakeBorder(context,padded,margin,margin,margin,margin,BorderTypes.Constant,Scalar.All(127));
            return Analyze(padded,false,ct).Select(f=>f with {X=(float)((f.X-margin)/scale),Y=(float)((f.Y-margin)/scale),Width=(float)(f.Width/scale),Height=(float)(f.Height/scale)}).ToArray();
        }
        finally {_gate.Release();}
    }
    private static void Validate(SKCodec? codec,long maxPixels)
    {
        if(codec==null || codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png) || codec.Info.Width<=0 || codec.Info.Height<=0 || (long)codec.Info.Width*codec.Info.Height>maxPixels) throw new FaceException("Ảnh phải là JPEG/PNG hợp lệ, không vượt giới hạn pixel (tối đa 40 triệu pixel).");
    }
    private IReadOnlyList<DetectedFace> Analyze(Mat image,bool detailed,CancellationToken ct)
    {
        if(image.Empty()) throw new FaceException("Không giải mã được ảnh.");
        if(!Ready) throw new FaceException("Chưa có model YuNet/SFace trong App_Data/face-models.");

        _recognizer ??= CvDnn.ReadNetFromOnnx(Path.Combine(Root,"sface.onnx"));
        var candidates=new List<float[]>();var imageWidth=image.Width;var imageHeight=image.Height;
        Detect(new Rect(0,0,image.Width,image.Height),1280);
        if(detailed && Math.Max(image.Width,image.Height)>2000)
        {
            const int tile=2048,step=1600;
            for(var y=0;y<imageHeight;y+=step) for(var x=0;x<imageWidth;x+=step)
                Detect(new Rect(x,y,Math.Min(tile,imageWidth-x),Math.Min(tile,imageHeight-y)),1024);
        }
        var selected=new List<float[]>();
        foreach(var face in candidates.OrderByDescending(f=>f[14]))
            if(!selected.Any(other=>Iou(face,other)>0.35f)) selected.Add(face);
        var results=new List<DetectedFace>();
        foreach(var face in selected.Take(500))
        {
            ct.ThrowIfCancellationRequested();
            if(face[2]<20 || face[3]<20) continue;
            using var transform=Alignment(face);using var aligned=new Mat();
            Cv2.WarpAffine(image,aligned,transform,new Size(112,112),InterpolationFlags.Linear);
            using var blob=CvDnn.BlobFromImage(aligned,1,new Size(112,112),Scalar.All(0),true,false);
            _recognizer!.SetInput(blob);using var feature=_recognizer.Forward();
            var vector=new float[(int)feature.Total()]; Marshal.Copy(feature.Data,vector,0,vector.Length);
            if(vector.Length!=128 || vector.Any(v=>!float.IsFinite(v))) continue;
            results.Add(new(face[0],face[1],face[2],face[3],face[14],vector));
        }
        return results;
        void Detect(Rect region,int edge)
        {
            ct.ThrowIfCancellationRequested();using var crop=new Mat(image,region); using var reduced=new Mat();
            var scale=Math.Min(1d,edge/(double)Math.Max(region.Width,region.Height));
            Cv2.Resize(crop,reduced,new Size(Math.Max(32,(int)(region.Width*scale)),Math.Max(32,(int)(region.Height*scale))));
            if(_detector==null || _detectorSize!=reduced.Size()){_detector?.Dispose();_detectorSize=reduced.Size();_detector=FaceDetectorYN.Create(Path.Combine(Root,"yunet.onnx"),"",_detectorSize,0.8f,0.3f,5000);}using var faces=new Mat();_detector.Detect(reduced,faces);
            var sx=region.Width/(float)reduced.Width;var sy=region.Height/(float)reduced.Height;
            var rows=faces.Rows;for(int r=0;r<rows;r++) { var f=new float[15];for(int c=0;c<15;c++)f[c]=faces.At<float>(r,c);
                f[0]=f[0]*sx+region.X;f[1]=f[1]*sy+region.Y;f[2]*=sx;f[3]*=sy;
                for(int c=4;c<14;c+=2){f[c]=f[c]*sx+region.X;f[c+1]=f[c+1]*sy+region.Y;}
                candidates.Add(f);
            }
        }
    }
    private static Mat Alignment(float[] face)
    {
        double[] dx={38.2946,73.5318,56.0252,41.5493,70.7299};double[] dy={51.6963,51.5014,71.7366,92.3655,92.2041};
        var mx=Enumerable.Range(0,5).Average(i=>(double)face[4+i*2]);var my=Enumerable.Range(0,5).Average(i=>(double)face[5+i*2]);
        var ux=dx.Average();var uy=dy.Average();double dot=0,cross=0,norm=0;
        for(int i=0;i<5;i++){var x=face[4+i*2]-mx;var y=face[5+i*2]-my;dot+=x*(dx[i]-ux)+y*(dy[i]-uy);cross+=x*(dy[i]-uy)-y*(dx[i]-ux);norm+=x*x+y*y;}
        if(norm<1e-6)throw new FaceException("Mốc khuôn mặt không hợp lệ.");
        var a=dot/norm;var b=cross/norm;
        var matrix=new Mat(2,3,MatType.CV_64FC1);
        matrix.Set(0,0,a);matrix.Set(0,1,-b);matrix.Set(0,2,ux-a*mx+b*my);
        matrix.Set(1,0,b);matrix.Set(1,1,a);matrix.Set(1,2,uy-b*mx-a*my);
        return matrix;
    }
    private static float Iou(float[] a,float[] b) {var w=Math.Max(0,Math.Min(a[0]+a[2],b[0]+b[2])-Math.Max(a[0],b[0]));var h=Math.Max(0,Math.Min(a[1]+a[3],b[1]+b[3])-Math.Max(a[1],b[1]));var intersection=w*h;return intersection/Math.Max(1,a[2]*a[3]+b[2]*b[3]-intersection);}
    public void Dispose(){_detector?.Dispose();_recognizer?.Dispose();_gate.Dispose();}
}




