# Photographer workspace

## Chạy dự án

Yêu cầu: Windows x64, .NET 8 SDK/runtime, SQL Server. Chọn profile HTTPS vì cookie xác thực chỉ được gửi qua HTTPS.

```powershell
dotnet restore EventPhotoFinder/EventPhotoFinder.csproj
dotnet ef database update --project EventPhotoFinder/EventPhotoFinder.csproj
dotnet run --project EventPhotoFinder/EventPhotoFinder.csproj --launch-profile https
```

Mở `https://localhost:7267/Photographer`. Đăng nhập tài khoản thợ ảnh đã đăng ký. Admin phải gán một gói đang hoạt động, đã đến ngày bắt đầu và chưa hết hạn trước khi tạo album.

Nếu Visual Studio hoặc ứng dụng đang giữ file build, dừng phiên debug trước khi build/chạy lại. Có thể kiểm tra build mà không dừng phiên hiện tại bằng:

```powershell
dotnet build EventPhotoFinder/EventPhotoFinder.csproj -c PhotographerValidation
```

Migration `20261009103000_BaoVeMaChiaSeAlbum` thêm cột nullable `Album.MaChiaSeBaoVe` để lưu token được bảo vệ bằng ASP.NET Data Protection; hash token vẫn dùng làm khóa tra cứu. Không đổi hoặc xóa dữ liệu album cũ. Script SQL idempotent ở `docs/photographer-migration.sql` áp dụng SAU migration `20261009090842_TaoCauTrucDatabase`. Chưa thực thi migration trên SQL Server của người dùng.

`UngDungDesignTimeFactory` giúp lệnh EF xây model mà không chạy web startup/seed admin. Factory dùng biến môi trường `ConnectionStrings__DefaultConnection`, nếu thiếu dùng máy SQL đã khai báo trong yêu cầu: `LAPTOP-1OLPGQ5K\SUGAR`, database `EventPhotoFinderDb`, Windows Authentication. Khi thay server, đặt cùng biến môi trường cho lệnh EF và ứng dụng.

## Cấu hình

Development đã cấu hình trong `appsettings.Development.json`:

```json
{
  "Photographer": {
    "DataRoot": "App_Data",
    "PublicBaseUrl": "https://localhost:7267",
    "VisitorEnabled": false
  }
}
```

- `DataRoot`: thư mục dữ liệu ngoài `wwwroot`, tương đối với thư mục project hoặc đường dẫn tuyệt đối. Tài khoản chạy app cần quyền đọc/ghi. Logo ở `logos/{studioId}/{random}.png`. Thumbnail và preview trong database phải lưu đường dẫn tương đối dưới cùng root. Không nhận đường dẫn file từ form.
- `PublicBaseUrl`: origin HTTPS thật khi triển khai; HTTP chỉ được chấp nhận cho loopback. Không lấy host do client gửi để tạo link. Nếu dùng IIS Express, cấu hình origin đúng với cổng HTTPS của IIS Express. Localhost không truy cập được từ điện thoại khác.
- `VisitorEnabled`: giữ `false` cho đến khi đã tích hợp route `/a/{token}`. Bật cờ KHÔNG tự tạo trang Visitor. Link và QR hiện là đầu ra chia sẻ thật, nhưng route Visitor chưa tồn tại.
- Giữ bền vững và sao lưu Data Protection key ring. Token chia sẻ được mã hóa, cần cùng key ring sau restart/deploy để xem lại link. Nhiều instance phải chia sẻ key ring và application name. Không lưu key trong source control.
- Album cũ chỉ có hash: vào Chia sẻ, chọn **Thu hồi & tạo link mới** sau migration để khởi tạo token được bảo vệ. Không thể khôi phục plaintext từ hash cũ.
- Ngày sự kiện nhập ở múi giờ Việt Nam, lưu mốc đầu ngày UTC. Ngày hết hạn lưu hết ngày Việt Nam. Hạn lưu tính theo ngày lịch từ ngày tạo (ngày tạo là ngày 1); album không thể được gia hạn vượt hạn lưu của gói. Không hồi sinh album hết hạn/đang xóa từ màn hình sửa.
- Hạn mức album tháng dùng tháng theo giờ Việt Nam. Album đang xóa vẫn được tính. Worker dọn dữ liệu cần giữ metadata/tombstone để không mất lịch sử tính hạn mức.

## Chức năng đã triển khai

| Khu vực | Controller / view |
| --- | --- |
| Tổng quan | Thống kê riêng studio, album gần đây, gói và hạn mức tháng |
| Album | Tìm kiếm/lọc/phân trang; tạo/sửa; chọn bìa; đồng bộ; xác nhận xóa |
| Chi tiết | Thống kê ảnh, ảnh gần đây, tự cập nhật ảnh và tiến trình mỗi giây khi có tác vụ đang chờ/chạy |
| Chia sẻ | Link có thể xem lại; QR PNG tạo tại server; sao chép; tải QR; thu hồi link cũ |
| Hình ảnh | Phân trang, tìm tên file, lọc ảnh lỗi, preview kiểm tra quyền, chọn bìa và thử lại |
| Công việc | Danh sách/phân trang/lọc theo album hoặc trạng thái; thử lại tác vụ lỗi còn hạn mức |
| Studio | Tên/thông tin liên hệ, tải/thay/xóa logo JPEG/PNG có giải mã và encode lại |
| Tài khoản | Đổi mật khẩu với xác minh mật khẩu cũ; tăng phiên bản xác thực và đăng xuất |
| Gói | Hạn mức/tính năng gói hiện hành; tối đa 100 bản ghi lịch sử |

Mọi mutation dùng POST + anti-forgery. Base controller kiểm tra role, chủ studio, trạng thái hoạt động và phiên bản xác thực. Cookie validation áp dụng toàn app để tài khoản bị khóa hoặc phiên đã thu hồi không tiếp tục sử dụng cookie cũ. Preview và QR không đi qua static files; response riêng tư `no-store`, `nosniff`, `no-referrer`. Không trả embedding hoặc đường dẫn file nội bộ. Lỗi xử lý hiển thị mã lỗi và hướng dẫn an toàn; chi tiết kỹ thuật vẫn dành cho quản trị viên.

Album và job nhập đầu tiên được lưu trong cùng transaction. Các mutation album dùng transaction Serializable và `sp_getapplock` trên SQL Server để tuần tự hóa quota/thao tác; kiểm tra phần logic bằng SQLite, chưa kiểm tra lock đồng thời trên SQL Server thật. Retry giữ số lần thử, worker chịu trách nhiệm tăng khi claim. Lỗi nhập ảnh retry bằng `NhapAnhTuDrive` với `HinhAnhId`, lỗi nhận diện dùng `XuLyKhuonMat`. Một tác vụ đang chạy/chờ sẽ chặn yêu cầu xử lý trùng.

Logo: tối đa 2 MB, từ 32×32, không quá 4096 mỗi chiều và 4 triệu pixel; decode thật JPEG/PNG, encode PNG tối đa 512 mỗi chiều để loại dữ liệu phụ. Concurrency decode tối đa 2. File tên ngẫu nhiên ngoài webroot. Chặn path traversal/reparse points khi đọc. Dọn logo mới nếu save thất bại; dọn logo cũ sau commit.

## Nhập ảnh Google Drive tự động

Trang **Ảnh trong album** hiển thị lưới ảnh và có nút **Xử lý lại toàn bộ ảnh lỗi**. Một lần bấm xếp hàng các ảnh lỗi trong toàn album, không giới hạn ở trang hoặc tên đang lọc; chuyển tới chi tiết album để theo dõi tiến trình. Ảnh thành công, ảnh đang có tác vụ, ảnh hết lượt thử và lỗi nhận diện không đủ điều kiện được bỏ qua. Tác vụ cũ được tái sử dụng và giữ số lần thử; POST có anti-forgery, transaction và kiểm tra chủ studio/gói/hạn album. Nếu Drive từ chối quyền truy cập, cần sửa quyền nguồn trước khi thử lại.

Sau **Lưu & tải ảnh Drive**, ứng dụng chuyển tới chi tiết album. Worker kiểm tra tác vụ mỗi 500 ms; ảnh thu nhỏ của Drive được tải và hiện trước bản gốc theo từng trang (100 ảnh), không cần tải lại trang hoặc chờ nhận diện khuôn mặt. Trang chi tiết hiển thị 48 ảnh gần nhất; **Quản lý tất cả ảnh** mở danh sách có phân trang.

Cần bật **Google Drive API** trong Google Cloud project, tạo API key giới hạn chỉ Google Drive API và IP máy chủ nếu triển khai. Đặt key bằng biến môi trường trước khi chạy app, không commit key vào JSON:

```powershell
$env:GoogleDrive__ApiKey = 'YOUR_GOOGLE_DRIVE_API_KEY'
dotnet run --project EventPhotoFinder/EventPhotoFinder.csproj --launch-profile https
```

Thư mục và ảnh phải cho phép **Bất kỳ ai có liên kết** xem/tải. Hỗ trợ resource key của link. API key không cấp quyền đọc thư mục riêng tư; trường hợp đó cần tích hợp OAuth riêng. Nếu thiếu key/quyền, tiến trình ghi lỗi rõ ràng; sau khi sửa cấu hình và khởi động lại, bấm **Đồng bộ từ Drive** hoặc thử lại tác vụ còn lượt.

- Chỉ JPEG/PNG ở cấp trực tiếp, không duyệt thư mục con. Đọc toàn bộ các trang danh sách; giới hạn gói áp dụng cho ảnh mới. Đồng bộ cập nhật nguồn thay đổi, không xóa ảnh cũ chỉ vì không còn trong danh sách Drive.
- Mặc định tối đa 200 MB/tệp, 40 triệu pixel; cấu hình `GoogleDrive:MaxFileMegabytes`, `GoogleDrive:MaxPixels`. Decode ảnh thật, chuẩn hóa hướng EXIF, tạo JPEG thumbnail tối đa 2400px (JPEG quality 100) và bản gốc nguyên chất lượng dưới `App_Data/albums`. Lưu nguyên byte bản gốc JPEG/PNG ngoài webroot; không đưa API key hoặc link tải trực tiếp lên trình duyệt.
- Job có claim nguyên tử, lease 5 phút được gia hạn theo từng ảnh/trang; lỗi tạm thời tự thử lại có giới hạn. Đổi/xóa album được kiểm tra lại trước commit, preview mới bị hủy nếu tác vụ mất quyền xử lý. Ảnh nguồn thay đổi vô hiệu hóa dữ liệu khuôn mặt cũ.
- Đã nhập ảnh không đồng nghĩa đã nhận diện khuôn mặt. Đã có YuNet/SFace, worker quét và trang test selfie cho thợ ảnh (xem docs/FACE_RECOGNITION.md). Worker dọn album và trang Visitor đã được triển khai. Album nhập xong mang trạng thái sẵn sàng một phần.
- Không phát sinh migration mới cho Drive; cần migration Photographer đã mô tả ở trên nếu database chưa cập nhật. Không tự chạy migration trên database của người dùng.

Tài liệu API: https://developers.google.com/workspace/drive/api/reference/rest/v3/files/list ; https://developers.google.com/workspace/drive/api/guides/resource-keys

## Kiểm thử

```powershell
dotnet test EventPhotoFinder.Tests/EventPhotoFinder.Tests.csproj -p:OutputPath=bin/PhotographerCheck/
```

Kiểm thử dùng ASP.NET TestServer và SQLite tạm trong RAM, tạo 2 studio độc lập, không kết nối SQL Server thật. Bao gồm render các view qua HTTP, ownership đọc/ghi/QR/ảnh, anti-forgery, quota, gói chưa bắt đầu/đã tắt, cập nhật ngày/mật khẩu, đồng bộ trùng, retry giữ hạn mức, hết hạn, xóa idempotent, đổi mật khẩu/thu hồi phiên, phân trang, tạo PNG QR, upload logo và link Drive không hợp lệ. SQL migration được kiểm tra bằng `dotnet ef migrations has-pending-model-changes` và script generation; cần chạy smoke test SQL Server/HTTPS trên môi trường triển khai.

## Thư viện

- QRCoder **1.7.0**, MIT; QR PNG tạo bằng `QRCodeGenerator.GenerateQrCode` và `PngByteQRCode.GetGraphic`. Nguồn: https://github.com/Shane32/QRCoder
- SkiaSharp **3.119.4**, MIT (Skia native có thông báo giấy phép riêng trong package); dùng cho decode/encode logo, không dùng nhận diện khuôn mặt. Nguồn: https://www.nuget.org/packages/SkiaSharp/3.119.4
- Giữ cơ chế cookie + `PasswordHasher<NguoiDung>` hiện có. Chưa chuyển mô hình user của repository sang ASP.NET Identity; việc chuyển cần migration dữ liệu riêng.


### Tối ưu tốc độ hiển thị

Worker ưu tiên `thumbnailLink` do Drive API trả về, lưu ảnh nhỏ riêng tư rồi mới tải bản gốc để tạo preview lớn. Nếu Drive không có thumbnail hoặc thumbnail hết hạn/lỗi, vẫn nhập bằng bản gốc. Thumbnail tải tối đa 5 giây, 2 MB; chỉ nhận HTTPS từ googleusercontent.com và subdomain, không gửi API key sang host ảnh và không tự theo redirect. Không đưa URL thumbnail tạm lên trình duyệt. Có thể xem thumbnail trong trạng thái chờ nhập; preview lớn vẫn yêu cầu nhập hoàn tất và mọi ảnh đều kiểm tra chủ studio/hạn album.

Giao diện polling mỗi giây, chỉ thay ảnh có URL thay đổi; giữ nguyên thẻ ảnh đã tải khi có ảnh mới. Chưa đo thời gian thực tế trên thư mục Drive của người dùng. Thumbnail phụ thuộc khả năng cung cấp và tốc độ đáp ứng của Drive.


### Xem ảnh trong album

Lưới masonry bốn cột, hai cột trên điện thoại; thumbnail 2400px thay cho bản 400px. Bấm ảnh mở lightbox nền tối ngay trên trang, có tên ảnh, số thứ tự, nút chuyển/đóng, phím trái/phải và Escape, vuốt trên điện thoại. Chỉ tải một ảnh gốc đang xem, không tải tất cả bản gốc cùng lúc.

Ảnh gốc được lưu nguyên byte JPEG/PNG dưới `App_Data/albums`, giữ nguyên độ phân giải, metadata, màu và alpha của nguồn. Trình duyệt xử lý hướng EXIF. Không cần migration. Với ảnh đã nhập bằng phiên bản cũ, chọn Đồng bộ từ Drive: importer phát hiện đường dẫn preview cũ và tải lại để thay bằng bản gốc, kể cả khi version Drive không đổi. Trong lúc ảnh chưa nhập xong, lightbox dùng thumbnail và nâng lên bản gốc khi nhập hoàn tất.

### Ảnh gốc cho album đã nhập trước đây

Lightbox luôn gọi `/Photographer/HinhAnh/Goc/{id}`. Nếu bản gốc đã lưu thì trả file đó; nếu album chỉ còn preview cũ hoặc thumbnail thì tải `alt=media` từ Drive và cache nguyên byte dưới `App_Data/albums/{albumId}/originals`. Khóa cache bao gồm file ID, version, checksum và ngày sửa nguồn. Không dùng thumbnail làm ảnh lớn. Cache vẫn kiểm tra studio, trạng thái album và hạn dùng trước khi đọc, kiểm tra lại sau khi tải. Tối đa một lượt tải ảnh gốc theo yêu cầu đồng thời để hạn chế bộ nhớ khi tải file 200 MB. Nút **Tải ảnh gốc** trả nguyên file cùng tên ảnh. Không cần đồng bộ cả album để nâng chất lượng ảnh cũ trong lightbox; mở lần đầu cần chờ tải bản gốc 24–35 MB. Lưới vẫn dùng ảnh thu nhỏ để giữ tốc độ.

Lưới dùng thumbnail v3 tối đa 2400px, JPEG quality 100. Đồng bộ tự nâng cấp thumbnail cũ; nếu bản gốc đã có và version không đổi, dùng bản gốc trên ổ đĩa để tạo lại ảnh lưới. Giới hạn file Drive mặc định và giới hạn tối đa cấu hình là 200 MB, kiểm tra cả metadata, Content-Length và số byte thực nhận. Tải bản gốc có thời hạn 180 giây. Giới hạn 40 triệu pixel khi giải mã vẫn được áp dụng độc lập. Trong lúc nhập, ảnh nhỏ của Drive có thể hiện tạm rồi thay bằng thumbnail v3 khi bản gốc xử lý xong.


## Ảnh công khai tải được bằng trình duyệt nhưng API báo DRIVE_ACCESS

Importer ưu tiên Drive API `alt=media`. Nếu API trả lỗi truy cập chung `DRIVE_ACCESS`, thử đường tải công khai trên `drive.usercontent.google.com` mà không gửi API key hoặc header resource-key của API. Đường dự phòng vẫn kiểm tra MIME JPEG/PNG/octet-stream, giới hạn dung lượng và giải mã ảnh như đường API; không nhận trang HTML xác nhận tải. Chuyển hướng chỉ được theo đến HTTPS Google Drive/usercontent, tối đa ba lần.

Không dùng đường dự phòng khi `canDownload=false`, API key cấu hình sai, Google trả lỗi quyền cụ thể hoặc lỗi quota đã nhận diện. Thông báo tách `DRIVE_FILE_PERMISSION`, `DRIVE_DOWNLOAD_QUOTA`, `DRIVE_DAILY_QUOTA` và `DRIVE_QUOTA`. Sau deploy, thử lại một ảnh lỗi trước; nếu thành công có thể **Đồng bộ từ Drive** để nhập lại các ảnh lỗi còn lại. Ảnh gốc đã nhập thành công, cùng phiên bản nguồn, vẫn được bỏ qua.

## Xóa album và dữ liệu R2 (14/10/2026)

Xóa album làm album biến mất ngay khỏi danh sách, tổng quan và route chi tiết của thợ ảnh; link chia sẻ/ảnh bị thu hồi, job nhập/quét bị hủy. Metadata album và lịch sử job được giữ riêng cho kiểm toán/hạn mức tháng, không còn hiển thị như một album sử dụng được. Không xóa ảnh nguồn trên Google Drive hoặc logo studio.

`AlbumCleanupWorker` xử lý job `DonDepAlbum` có sẵn trong SQL, claim/lease 5 phút, deadline một lượt 4 phút, retry backoff và phục hồi job lease hết hạn sau restart. Dọn R2 theo đúng prefix `R2:KeyPrefix/albums/{albumId}/`, từng batch tối đa 1.000 object, gồm original/thumbnail/preview/display/file mồ côi. Xóa thư mục local ngoài webroot sau khi xác minh đúng đường dẫn và không chứa reparse point. Sau khi storage thành công, xóa vector/ảnh khỏi SQL và bỏ liên kết HinhAnhId ở job cũ. Lỗi List/Delete từng phần không được đánh dấu hoàn tất; dữ liệu SQL ảnh còn giữ để retry.

Lượt đầu dọn ngay trong nền; job lưu tiến độ 50% và lịch quét lại 15 phút sau, sau đó mới đánh dấu 100%. Lượt hai bắt các object/cache còn đang truyền lúc album bị xóa. Storage kiểm tra album trước/sau upload hoặc khôi phục cache, chặn ghi mới vào album đã xóa/hết hạn. Không cần migration schema; các job dọn đã chờ từ phiên bản cũ được worker xử lý khi ứng dụng chạy bản mới. R2 phải bật và key có quyền List/Delete trong bucket. Nếu có cấu hình AccountId R2 nhưng R2 đang tắt, job báo lỗi/giữ dữ liệu để bật lại và retry, không báo cloud đã sạch. Chế độ local-only không cấu hình AccountId chỉ dọn local.

Kiểm thử mới dùng SQLite, storage giả và SDK S3 client giả: album biến mất, ảnh/vector được dọn, giữ quota tombstone; dọn đúng album kể cả cache/orphan; 2.501 object qua ba batch, không chạm album ID có cùng tiền tố hoặc logo; lỗi xóa không báo thành công; quét lại bắt late upload và chặn ghi vào album đã xóa. Không chạy thao tác xóa trên bucket/SQL Server thật trong phiên này. Khi triển khai cần restart ứng dụng để worker mới chạy; xem Công việc/tiến trình dọn nếu R2 từ chối quyền hoặc lỗi mạng. Dữ liệu ảnh đã xóa thật trên R2 không thể phục hồi bằng revert code; cần backup riêng nếu muốn khôi phục.
