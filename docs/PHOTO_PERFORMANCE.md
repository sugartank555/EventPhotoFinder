# Tối ưu luồng ảnh Drive — 13/10/2026

Đã sửa trực tiếp pipeline MVC/Razor hiện có. Không đổi schema, framework, model/embedding/ngưỡng nhận diện, quyền chia sẻ hoặc byte ảnh gốc. Chưa đo trên Drive/R2/SQL Server và trình duyệt điện thoại thực; các số dưới đây là phép đo cục bộ với ảnh sinh tổng hợp.

## Bằng chứng từ code và thay đổi

| Điểm nghẽn quan sát được | Thay đổi |
| --- | --- |
| Import encode grid 2400px JPEG q100; request thợ ảnh decode/encode lại grid 960px và detail 1920px | Worker tạo trực tiếp grid 960px q78 và detail 1920px q82 trong một lần decode. Request ảnh mới trả đường dẫn đã lưu, không xử lý ảnh nặng hoặc tải gốc |
| Lightbox chia sẻ gọi `DriveOriginalService` khi mở ảnh; thumbnail chia sẻ dùng grid 2400px | Chia sẻ dùng `DisplayPhotoService`; chỉ `taiVe=true` tải gốc. Luồng thợ ảnh vẫn có nút chủ động xem/tải gốc |
| Thumbnail tạm còn encode/upload preview rồi xóa ngay | Chỉ tạo/upload thumbnail; không tạo preview tạm vô ích |
| Đồng bộ đọc riêng từng ảnh hai vòng, đếm quota từng ảnh mới và gia hạn lease cả khi nguồn không đổi | Đọc dictionary theo trang và một count; kiểm tra version/checksum/modifiedTime. Bỏ xử lý nguồn không đổi, gia hạn theo thời gian và trước thao tác dài |
| `db.Attach(job)` có thể gắn lại cả graph navigation; đối tượng dùng làm snapshot có thể bị sửa trước bước dọn file | Chỉ attach trạng thái job; giữ đường dẫn cũ trước commit, tránh xóa nhầm bản vừa tạo |
| Nâng cấp display có thể reset vector và đổi/tải lại bản gốc | Tái sử dụng đúng đường dẫn/byte gốc; không vô hiệu hóa vector hoặc xếp quét lại khi nguồn không đổi. Checksum MD5 của Drive chặn việc ghi sai phiên bản khi nguồn đổi trong lúc tải |
| Gallery thợ ảnh đổi 48 ảnh mới nhất mỗi poll; trang chia sẻ yêu cầu reload | Dùng 48 ảnh đầu theo ID ổn định; cập nhật từng ô trên cả hai trang. Giữ DOM/selection/cuộn, phân trang chia sẻ cập nhật khi album tăng. Trang quản lý ảnh vẫn phân trang toàn album |
| Gallery masonry không giữ kích thước trước khi ảnh tải | Grid 4:3 cố định, skeleton, eager 8 ảnh đầu/high priority 4 ảnh đầu trên trang chia sẻ, lazy phần sau, nút retry rõ ràng |
| Lightbox lỗi cũ có thể đến sau chuyển ảnh, thiếu retry/preload có giới hạn | Generation guard, hủy nguồn không còn cần, giữ tối đa hai ảnh preview liền kề và tái sử dụng ảnh trước. Không prefetch gốc; giảm prefetch khi Save-Data/2G |
| R2 cache object có thể gửi HEAD trùng; local cache miss tải cùng object nhiều lần | Gộp bằng lock theo key dạng stripes hữu hạn, kiểm tra cache sau lock, negative cache 3 giây. Positive cache vẫn 60 giây/3000 object; không cache quyền truy cập |

Worker SQL hiện có tiếp tục commit từng ảnh: thumbnail thành công xuất hiện trước khi tải gốc, không chờ toàn album. Lỗi tạm thời retry exponential backoff + jitter (tối đa 300 giây); kết quả đã commit được tái sử dụng khi đọc lại các trang sau retry/restart. Unique index `(AlbumId, MaTepDrive)`, transaction/album lock, quota và kiểm tra owner/lease/album còn hiệu lực vẫn được giữ. Gói/permission/embedding không đi vào cache chung. Số nhập thành công/lỗi/chờ là số **đã phát hiện/lưu**, không phải tổng số chưa đọc trên Drive.

Ảnh cũ chưa đồng bộ: tạo cache display từ grid đã có, không tải lại gốc trong request hiển thị. Lượt đầu vẫn có encode có giới hạn; bấm Đồng bộ để worker nâng cấp grid/preview. Preview legacy phụ thuộc độ phân giải grid cũ. Không tự chạy migration dữ liệu thật.

## Cấu hình

Đã thêm mặc định trong `appsettings.json`:

```json
"GoogleDrive": {
  "ImportPageSize": 100,
  "ImageConcurrency": 1,
  "ImageQueueCapacity": 16
}
```

`ImportPageSize` clamp 8–100, mặc định giữ 100 để không tăng số lần list Drive. `ImageConcurrency` clamp 1–2, dùng chung cho tạo biến thể, fallback legacy và lấy gốc theo yêu cầu; `ImageQueueCapacity` clamp 2–64 là tổng số lượt đang chạy/chờ được nhận vào bộ giới hạn ảnh. Worker import vẫn một job tuần tự mỗi instance, dùng SQL làm hàng đợi bền vững; không thêm `Task.Run` hoặc một hàng đợi album trong RAM. Lock theo ảnh và giới hạn admission không tăng theo số ID. Giới hạn file/pixel cũ tiếp tục áp dụng. Không tự tăng concurrency; cần đo RAM/CPU VPS trước khi đổi.

HTTP Drive dùng timeout riêng cho metadata 60s, thumbnail 5s, original 180s; bỏ timeout HttpClient 45s xung đột. Một lượt tải gốc+tạo biến thể của worker có deadline 240s, lease 5 phút được gia hạn trước tác vụ dài. Poll browser có timeout 15s và dừng sau lỗi liên tiếp. Retry ảnh do người dùng bấm sẽ đi lại endpoint có kiểm tra quyền, thêm cache buster để lấy chữ ký mới, không tạo vòng retry tự động.

R2 vẫn private. Endpoint controller/JSON vẫn `no-store` và kiểm tra album trước cấp ảnh (thợ ảnh kiểm tra lại album sau resolve; chia sẻ kiểm tra lại revision). URL ảnh có chữ ký giữ giới hạn 15–120s. Byte ảnh hiển thị có `Cache-Control: private, max-age=min(60, SignedUrlSeconds), immutable`; tải gốc dùng `private, no-store`. Quyền đã thu hồi không thể thu hồi byte đã tải về; cache riêng tư ngắn hạn có cửa sổ như URL đã cấp. Không public bucket, không đưa API key/resource key/path nội bộ vào JSON, không lưu signed URL dài hạn.

## Đo và kiểm thử

`tools/PhotoPerformanceProbe` sinh JPEG 3000×2000 bằng noise/gradient có seed, warm native/JIT rồi chạy 5 mẫu. Baseline tái hiện thuật toán cũ: decode/encode grid 2400/q100 rồi cold grid 960/q78 và detail 1920/q82. After gọi **code mới thật**, ghi local storage và resolve grid/detail. Baseline không gồm ghi disk; after có ghi disk. Đây là so sánh chi phí xử lý cục bộ, không phải benchmark HTTP E2E hay phép chứng minh tốc độ production.

Kết quả gốc được lưu ở [photo-performance-synthetic.json](photo-performance-synthetic.json):

| Chỉ số / một ảnh sinh tổng hợp | Trước | Sau |
| --- | ---: | ---: |
| Median xử lý pipeline probe | 487.07 ms | 210.64 ms |
| Byte thumbnail chia sẻ | 3,416,068 | 116,543 |
| Byte lightbox chia sẻ | 3,506,481 (gốc) | 540,117 (preview) |
| Byte grid thợ ảnh | 109,932 | 116,543 |
| Tổng biến thể lưu, không tính gốc | 4,067,108 | 656,660 |
| Decode trong request display ảnh mới | 2 (grid + detail khi cache lạnh) | 0 |

Grid thợ ảnh trên mẫu này lớn hơn khoảng 6% vì resize trực tiếp từ nguồn; không kết luận mọi ảnh thumbnail đều nhỏ hơn. After resolve không truy cập mạng; cold/warm timing từng mẫu có trong JSON. Không dùng kết quả probe để suy ra TTFP, FPS, dung lượng toàn album hay tốc độ mạng thật.

Kiểm thử: build .NET 8 và **117 test pass**, gồm nghiệp vụ account/chia sẻ/quyền/thợ ảnh/ZIP/face vector hiện có; thêm kiểm tra ảnh gốc giữ nguyên byte, preview sẵn trước request, dùng preview trong lightbox chia sẻ, nâng cấp display giữ đường dẫn gốc/vector, checksum nguồn và queue/cancellation. Album 8/120 ảnh với Drive giả lập: thumbnail có trước full download, lỗi tạm thời giữa chừng, lease hết hạn/recovery, retry/sync không tạo trùng hoặc tải lại ảnh hoàn tất; API giới hạn 48 ảnh. Test 16 reader đồng thời chỉ download một remote object. Hai suite Node pass: giữ DOM, nguồn không đổi không request lại, một revision chỉ refresh một ảnh, error retry bằng nút, lazy-load, preload tối đa hai preview, di chuyển nhanh không ghi đè trạng thái.

```powershell
dotnet test EventPhotoFinder.Tests/EventPhotoFinder.Tests.csproj -c PhotographerValidation --no-restore
node EventPhotoFinder.Tests/Client/gallery-tests.cjs
node EventPhotoFinder.Tests/Client/progressive-gallery-tests.cjs
dotnet run --project tools/PhotoPerformanceProbe/PhotoPerformanceProbe.csproj -c PhotographerValidation
```

Trong môi trường sandbox, testhost bị chặn loopback; test đã chạy thành công ngoài sandbox. Probe restore báo NU1900 vì không truy cập được NuGet vulnerability feed; không phải lỗi build/test, chưa hoàn thành audit dependency qua feed đó.

Telemetry backend có Meter `EventPhotoFinder.Photos`, histogram `photo.stage.duration` (ms) và counter `photo.stage.bytes`, tag `stage`: `drive.folder/list/thumbnail/original`, `image.decode/encode/variants/thumbnail`, `storage.write`, `display.resolve`. `image.variants` bao gồm cả storage nên không cộng tổng với các stage con. Không gắn token/URL/album cá nhân vào metric. Browser có `window.EventPhotoPerformance` đếm load/error và thời gian cập nhật DOM, thời gian từ lúc watch đến image load; đây không phải paint/FPS và không phải thời gian transfer thuần.

Chưa kiểm chứng: Drive/R2/SQL Server thật, cold/warm cache R2, TTL thực trên trình duyệt, mạng Slow 3G/offline, FPS/CLS/mobile và độ chính xác YuNet/SFace trên ảnh/selfie thật. Để nghiệm thu thực: dùng album thử nhỏ/lớn được phép truy cập, ghi HAR và Performance trace ở cold/warm + Slow 3G, thời điểm thumbnail đầu trong viewport, request/bytes, scroll/lightbox; thử đổi ảnh nhanh, lỗi/expire chữ ký, thu hồi link/password, ZIP/gốc và tìm mặt. Cross-origin R2 có thể thiếu Resource Timing size, dùng HAR thay vì coi 0 byte là phép đo.

## Hoàn tác

Không có migration database hoặc thay đổi secrets. Có thể revert source/config và deploy lại phiên bản cũ; thumbnail JPEG và đường dẫn `-original.jpg/png` vẫn tương thích. Bản gốc cũ được giữ khi chỉ nâng cấp biến thể; embedding không đổi. Không xóa hàng loạt file hoặc chạy đồng bộ thật trong phiên này. Biến thể mới là cache có thể tái tạo; nếu hoàn tác, giữ nguyên object/file để tránh mất ảnh.
