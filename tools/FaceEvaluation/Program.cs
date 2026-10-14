using System.Text.Json;
using System.Security.Cryptography;
using EventPhotoFinder.Services.FaceRecognition;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;

if(args.Length!=3)throw new ArgumentException("Use: APP_ROOT DATASET.json REPORT.json. Dataset must contain consented, labelled query/album image pairs.");
var root=Path.GetFullPath(args[0]);var manifest=Path.GetFullPath(args[1]);
var dataset=JsonSerializer.Deserialize<Dataset>(await File.ReadAllTextAsync(manifest),new JsonSerializerOptions{PropertyNameCaseInsensitive=true}) ?? throw new ArgumentException("Invalid dataset.");
if(!dataset.ConsentConfirmed || dataset.Pairs.Length==0 || !dataset.Pairs.Any(p=>p.SamePerson) || !dataset.Pairs.Any(p=>!p.SamePerson))
    throw new ArgumentException("Confirm permission and include positive and negative pairs. No accuracy claim can be made from an empty or one-class dataset.");
using var engine=new OpenCvFaceEngine(new EvaluationEnvironment{ContentRootPath=root},Options.Create(new FaceRecognitionOptions()));
if(!engine.Ready)throw new InvalidOperationException("Install YuNet/SFace models before evaluation.");
var scores=new List<(bool Expected,float Score,bool Detected)>();
foreach(var pair in dataset.Pairs){
    IReadOnlyList<DetectedFace>? query=null,album=null;
    try{
        var queryFile=Resolve(pair.Query);var photoFile=Resolve(pair.Photo);
        var bytes=await File.ReadAllBytesAsync(queryFile);
        try{query=await engine.AnalyzeBytesAsync(bytes,default);}finally{CryptographicOperations.ZeroMemory(bytes);}
        album=await engine.AnalyzeFileAsync(photoFile,true,default);
        var score=-1f;
        foreach(var face in album){var vector=FaceVectors.Encode(face.Vector);try{score=Math.Max(score,FaceVectors.BestCosine(query,vector));}finally{CryptographicOperations.ZeroMemory(vector);}}
        scores.Add((pair.SamePerson,score,query.Count>0 && album.Count>0));
    }finally{
        foreach(var faces in new[]{query,album})if(faces!=null)foreach(var face in faces)Array.Clear(face.Vector);
    }
}
var thresholds=new[]{.36f,.40f,.45f,.50f,.55f,.60f,.65f,.70f,.75f,.80f};
var metrics=thresholds.Select(threshold=>{
    var tp=scores.Count(s=>s.Expected && s.Score>=threshold);var fp=scores.Count(s=>!s.Expected && s.Score>=threshold);
    var fn=scores.Count(s=>s.Expected && s.Score<threshold);var tn=scores.Count(s=>!s.Expected && s.Score<threshold);
    return new{threshold,tp,fp,fn,tn,precision=tp+fp==0?(double?)null:(double)tp/(tp+fp),recall=tp+fn==0?(double?)null:(double)tp/(tp+fn),falsePositiveRate=fp+tn==0?(double?)null:(double)fp/(fp+tn)};
}).ToArray();
var report=new{evaluatedAtUtc=DateTime.UtcNow,model=FaceVectors.Model,version=FaceVectors.Version,pipeline=FaceVectors.Pipeline,pairs=scores.Count,positivePairs=scores.Count(s=>s.Expected),negativePairs=scores.Count(s=>!s.Expected),undetectedPairs=scores.Count(s=>!s.Detected),metrics,note="Local labelled pairs only. Results do not automatically change the production threshold. Report contains no image paths, embeddings or identity labels."};
await File.WriteAllTextAsync(Path.GetFullPath(args[2]),JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));
Console.WriteLine($"Evaluated {scores.Count} pairs; {scores.Count(s=>!s.Detected)} pairs missing detectable faces. Report saved.");

string Resolve(string relative){
    var datasetRoot=Path.GetDirectoryName(manifest)!;var path=Path.GetFullPath(relative,datasetRoot);
    if(!path.StartsWith(datasetRoot+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase) || !File.Exists(path) || new FileInfo(path).Length>SelfieAnalysis.MaxBytes)
        throw new ArgumentException("Image must exist within the dataset directory and be at most 200 MB.");
    return path;
}
sealed record Pair(string Query,string Photo,bool SamePerson);
sealed record Dataset(bool ConsentConfirmed,Pair[] Pairs);
sealed class EvaluationEnvironment:IWebHostEnvironment{
    public string ApplicationName{get;set;}="FaceEvaluation";public string EnvironmentName{get;set;}="Testing";
    public string ContentRootPath{get;set;}="";public IFileProvider ContentRootFileProvider{get;set;}=new NullFileProvider();
    public string WebRootPath{get;set;}="";public IFileProvider WebRootFileProvider{get;set;}=new NullFileProvider();
}
