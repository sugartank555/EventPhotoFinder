# Cloudflare R2 storage

R2 được tích hợp làm kho ảnh chính khi `R2:Enabled=true`. Bucket trong phiên này: `cdshot`; object prefix `eventphotofinder/`. Ảnh gốc, ảnh lưới, thumbnail tạm và logo được tải lên nguyên byte. Model nhận diện và vector/database vẫn ở máy chủ/SQL Server.

## Cấu hình

Thông tin đăng nhập đã đặt trong User Secrets của project. Không đặt key vào source control. Production dùng biến môi trường hoặc kho secrets:

```json
{
  "R2": {
    "Enabled": true,
    "AccountId": "YOUR_ACCOUNT_ID",
    "BucketName": "cdshot",
    "AccessKeyId": "YOUR_ACCESS_KEY_ID",
    "SecretAccessKey": "YOUR_SECRET_ACCESS_KEY",
    "KeyPrefix": "eventphotofinder",
    "SignedUrlSeconds": 60
  }
}
```

Token cần quyền đọc/ghi object cho bucket cdshot. Giữ bucket riêng tư; không cần bật r2.dev, public custom domain hoặc CORS để hiển thị thẻ img bằng liên kết đã ký. Website kiểm tra chủ studio, phiên tài khoản, hạn album trước khi cấp URL đọc tối đa 60 giây (cấu hình clamp 15–120 giây). URL đã cấp có thể tiếp tục dùng đến hết hạn ngay cả khi album bị thu hồi trong khoảng đó. Không đưa secret vào HTML/JavaScript.

## Chạy

Stop → Build → chạy lại ứng dụng profile HTTPS. Ảnh cũ có thể mở ngay sau migration vì đường dẫn tương đối trong database được giữ nguyên. Không cần migration database.

Upload sử dụng AWSSDK.S3, endpoint cố định theo AccountId, region auto, path-style, không dùng Streaming SigV4 không tương thích R2. Sau upload kiểm tra kích thước và metadata SHA-256; khi tải về kiểm tra SHA-256 thực nhận. Giới hạn 200 MB được áp dụng cả upload và download. Bản gốc không được resize hay encode lại khi chuyển R2.

Ảnh trình duyệt tải trực tiếp từ R2 qua URL ngắn hạn sau khi được controller cho phép. Nhận diện lấy bản gốc từ R2 vào cache riêng tư khi cần; cache quét được xóa sau phân tích. Local files có thể vẫn được giữ làm cache hoặc bản dự phòng, không cần public webroot.

## Chuyển ảnh hiện có

Tool kiểm tra thật upload/download/checksum/presigned URL rồi chuyển file JPEG/PNG/WebP dưới App_Data/albums và App_Data/logos, bỏ qua model và file tạm:

```powershell
dotnet run --project tools/R2Migration/R2Migration.csproj -r win-x64 --self-contained false -- 'C:\Users\admin\source\repos\EventPhotoFinder\EventPhotoFinder'
```

Thêm `--check` để chỉ chạy kiểm tra kết nối bằng ảnh mẫu và xóa mẫu sau kiểm tra. Kết quả migration lưu `App_Data/r2-migration.json`. Trong phiên tích hợp, đã chuyển 105 ảnh (~799.5 MB), xác nhận kích thước/checksum metadata, giữ các bản local. Không xóa bản local hàng loạt tự động. Có thể chạy lại tool để đồng bộ lại các file được tạo sau lần chuyển đầu.

Nguồn tương thích SDK: https://developers.cloudflare.com/r2/examples/aws/aws-sdk-net/

## Dọn dữ liệu khi xóa album

Worker dọn album xóa toàn bộ object dưới `eventphotofinder/albums/{albumId}/` (thay `eventphotofinder` bằng `R2:KeyPrefix` đang cấu hình), gồm cả bản gốc, biến thể/cache và object không còn tham chiếu trong database. Mỗi batch tối đa 1.000 key; kiểm tra lỗi từng object và list lại đến khi prefix trống. Không xóa bucket, không đụng logo/model hoặc album khác. Album 7 không khớp prefix album 70 vì có dấu `/` sau ID. Cần token R2 có quyền List và Delete; lỗi sẽ giữ job để retry, không báo đã hoàn tất.

Dữ liệu được dọn trong nền khi ứng dụng chạy bản mới, có lượt quét lại sau 15 phút để bắt request cũ còn đang truyền. Album ẩn/ngừng truy cập ngay khi người dùng xác nhận xóa. Chưa thực hiện xóa trên R2 thật trong phiên phát triển; chỉ kiểm chứng qua client/storage giả. Không cần public bucket hoặc thay secrets.
