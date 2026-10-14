namespace EventPhotoFinder.Services.Photographer;

public static class JobRecovery
{
    public static string Guidance(string? code) => code switch
    {
        "DRIVE_NOT_CONFIGURED" or "DRIVE_KEY_IP_BLOCKED" or "DRIVE_KEY_REFERRER_BLOCKED" or "R2_ACCESS" or "R2_BUCKET" or "STORAGE_PERMISSION" or "IMAGE_RUNTIME" => "Liên hệ quản trị viên để kiểm tra dịch vụ lưu trữ. Thử lại sau khi cấu hình được khắc phục.",
        "DRIVE_ACCESS" or "DRIVE_PERMISSION" or "DRIVE_FOLDER" or "DRIVE_NOT_FOUND" => "Kiểm tra link và quyền chia sẻ thư mục Google Drive, sau đó thử lại.",
        "R2_NETWORK" or "DRIVE_IMPORT" or "DRIVE_NETWORK" => "Kết nối lưu trữ có thể đang gián đoạn. Chờ một lúc rồi thử lại; nếu lỗi lặp lại, liên hệ hỗ trợ.",
        "DRIVE_DOWNLOAD_QUOTA" or "DRIVE_DAILY_QUOTA" or "DRIVE_QUOTA" => "Google Drive đang giới hạn lượt tải. Chờ hạn mức được khôi phục trước khi thử lại; nếu kéo dài, liên hệ hỗ trợ.",
        "CLEANUP_ATTEMPTS" => "Tác vụ dọn dữ liệu đã hết lượt thử. Liên hệ quản trị viên; dữ liệu có thể chưa được dọn xong.",
        "CLEANUP_ACTIVE" => "Album còn hoạt động nên chưa thể dọn dữ liệu. Kiểm tra thời hạn và trạng thái album trước khi tiếp tục.",
        _ => "Kiểm tra thông báo lỗi và ảnh liên quan. Thử lại sau khi khắc phục nguyên nhân; nếu lỗi lặp lại, liên hệ hỗ trợ."
    };
}
