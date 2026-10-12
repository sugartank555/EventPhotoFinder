using EventPhotoFinder.Services.Storage;
using EventPhotoFinder.Models;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using SkiaSharp;
var project=Path.GetFullPath(args[0]);
var config=new ConfigurationBuilder().AddJsonFile(Path.Combine(project,"appsettings.json"),false).AddUserSecrets<Album>().AddEnvironmentVariables().Build();
var options=config.GetSection("R2").Get<R2Options>() ?? throw new Exception("Missing R2 configuration.");
using var remote=new R2PhotoStore(Options.Create(options));if(!remote.Enabled)throw new Exception("R2 is disabled.");
var root=Path.GetFullPath(config["Photographer:DataRoot"] ?? "App_Data",project);
Directory.CreateDirectory(root);
var probe=Path.Combine(root,"r2-check-"+Guid.NewGuid().ToString("N")+".png");var received=probe+".received";
var probeKey="logos/0/r2-check-"+Guid.NewGuid().ToString("N")+".png";
try
{
    using var bitmap=new SKBitmap(32,32);bitmap.Erase(SKColors.Green);using var png=bitmap.Encode(SKEncodedImageFormat.Png,100);await File.WriteAllBytesAsync(probe,png.ToArray());
    await remote.UploadAsync(probeKey,probe,default);
    if(!await remote.DownloadAsync(probeKey,received,default) || !File.ReadAllBytes(probe).SequenceEqual(File.ReadAllBytes(received)))throw new Exception("R2 roundtrip failed.");
    var signed=await remote.GetUrlAsync(probeKey,null,default);
    using var http=new HttpClient();using var response=await http.GetAsync(signed);
    if(!response.IsSuccessStatusCode || !(await response.Content.ReadAsByteArrayAsync()).SequenceEqual(File.ReadAllBytes(probe)))throw new Exception("Signed R2 read failed.");
    Console.WriteLine("R2 upload, checksum, download and signed private URL verified.");
}
catch(Amazon.S3.AmazonS3Exception ex){Console.WriteLine($"R2 failed: status={(int)ex.StatusCode}; code={ex.ErrorCode}");Environment.ExitCode=1;return;}
finally
{
    try{await remote.DeleteAsync(probeKey,default);}catch{}
    if(File.Exists(probe))File.Delete(probe);if(File.Exists(received))File.Delete(received);
}
if(args.Contains("--check"))return;
var files=new List<string>();foreach(var folder in new[]{"albums","logos"})
{
    var directory=Path.Combine(root,folder);if(!Directory.Exists(directory))continue;
    files.AddRange(Directory.EnumerateFiles(directory,"*",SearchOption.AllDirectories).Where(p=>new[]{".jpg",".jpeg",".png",".webp"}.Contains(Path.GetExtension(p).ToLowerInvariant())));
}
var bytes=files.Sum(p=>new FileInfo(p).Length);Console.WriteLine($"Migrating {files.Count} images; {bytes/1024d/1024:0.0} MB.");
var completed=0;
foreach(var file in files)
{
    if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)throw new Exception("Symlink image not allowed.");
    var relative=Path.GetRelativePath(root,file).Replace((char)92,(char)47);
    await remote.UploadAsync(relative,file,default);completed++;
    if(completed%10==0 || completed==files.Count)Console.WriteLine($"Verified {completed}/{files.Count} images.");
}
await File.WriteAllTextAsync(Path.Combine(root,"r2-migration.json"),System.Text.Json.JsonSerializer.Serialize(new{Utc=DateTime.UtcNow,Bucket=options.BucketName,Images=completed,Bytes=bytes,LocalCopiesPreserved=true}));
Console.WriteLine("Migration completed. Local originals preserved; database paths unchanged.");
