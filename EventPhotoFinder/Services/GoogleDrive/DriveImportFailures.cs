using Amazon.S3;
using System.Net;
namespace EventPhotoFinder.Services.GoogleDrive;
public static class DriveImportFailures
{
    public static DriveException Classify(Exception ex)
    {
        if(ex is DriveException known)return known;
        if(ex is EventPhotoFinder.Services.Photographer.PlanLimitException)return new("PLAN_STORAGE",ex.Message);
        var cause=ex.GetBaseException();
        if(cause is UnauthorizedAccessException)return new("STORAGE_PERMISSION","Máy chủ không có quyền ghi thư mục ảnh. Cấp quyền Modify cho app pool ở thư mục data trên VPS.");
        if(cause is DllNotFoundException or BadImageFormatException)return new("IMAGE_RUNTIME","Máy chủ thiếu thư viện xử lý ảnh Windows x64 hoặc Visual C++ x64. Kiểm tra libSkiaSharp.dll và bộ cài Visual C++ trên VPS.");
        if(ex is AmazonS3Exception s3){
            if(s3.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized)return new("R2_ACCESS","Không ghi được ảnh lên R2. Kiểm tra Access Key, Secret Key và quyền ghi bucket trong production.json.");
            if(s3.StatusCode==HttpStatusCode.NotFound)return new("R2_BUCKET","Không tìm thấy bucket R2. Kiểm tra AccountId và BucketName trên VPS.");
            return new("R2_NETWORK","R2 chưa nhận được ảnh. Kiểm tra kết nối HTTPS từ VPS tới R2; hệ thống sẽ thử lại.",true);
        }
        return new("DRIVE_IMPORT","Không tải được ảnh. Kiểm tra kết nối và thư mục lưu ảnh, sau đó thử lại.",true);
    }
}
