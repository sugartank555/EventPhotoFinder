# Nghiệm thu P0–P3

## Cấu hình công khai

Tên miền đã xác nhận: `https://cdshot.id.vn`. Canonical, Open Graph và sitemap chỉ dùng `Photographer:PublicBaseUrl`, không lấy Host của request. Sitemap chỉ liệt kê trang chủ, quyền riêng tư và hỗ trợ.

Điền `Website:OperatorName`, `SupportEmail`, `PrivacyEmail`, `SupportUrl`, `BackupNotice` trong cấu hình production ngoài thư mục publish. Các trường trống không được hiển thị; không có thông tin liên hệ hoặc cam kết backup tự tạo. URL hỗ trợ phải HTTPS, email không được chứa ký tự điều khiển. Nội dung này mô tả triển khai, không xác nhận tuân thủ pháp lý.

Nếu có reverse proxy, khai báo `TrustedProxy:Enabled=true` và IP thực trong `KnownProxies`. Chỉ nhận `X-Forwarded-For`/`X-Forwarded-Proto` từ proxy được khai báo, giới hạn một hop; không nhận forwarded Host. Đừng khai báo `0.0.0.0/0`. Kiểm tra trên staging rằng IP client đến đúng trước khi bật giới hạn tần suất cho toàn bộ người dùng.

Đăng ký mới yêu cầu 12–128 ký tự, giống đổi mật khẩu hiện có. Đăng nhập tài khoản cũ vẫn chấp nhận mật khẩu ngắn; không tự đổi mật khẩu hay thu hồi tài khoản.

## P1: tìm ảnh

- Khách dự sự kiện dùng JPEG/PNG tối đa 20 MB; studio giữ giới hạn 200 MB. Kiểm tra dung lượng/định dạng trước submit, trạng thái đang tìm, thay file sau lỗi và quay lại bằng Back. Camera vẫn chỉ gửi ảnh khi submit.
- Máy chủ giới hạn hai phiên tìm selfie cùng lúc để chặn tích lũy bộ đệm chờ inference; trả hướng dẫn thử lại khi bận. Đây là giới hạn mỗi process, không thay thế giới hạn toàn cụm.
- Kiểm tra không có index, không có mặt trong query, không có kết quả, query nhiều người và kết quả có người nhầm. Album chỉ kết quả vẫn cần grant hợp lệ trước cấp ảnh hoặc ZIP.
- Đo nhận diện bằng dataset đã được phép sử dụng: sao chép `face-evaluation.example.json` vào thư mục dataset riêng, thêm ảnh và nhãn, xác nhận `consentConfirmed`, chạy:

```powershell
dotnet run --project tools/FaceEvaluation -- EventPhotoFinder PATH_TO_DATASET/pairs.json artifacts/face-evaluation.json
```

Công cụ so sánh selfie với ảnh album, xuất TP/FP/FN/TN, precision/recall và tỷ lệ nhầm ở các ngưỡng 0.36–0.80. Không xuất vector, đường dẫn ảnh hoặc tên người; không tự đổi ngưỡng production. Cần đủ ảnh thật đa dạng, tách tập chọn ngưỡng khỏi tập nghiệm thu; dataset mẫu không phải kết quả đánh giá.

## P2: studio

- Dashboard: số tác vụ theo studio, album hết hạn trong 7 ngày, gói sắp hết hạn, hạn mức album.
- Filter album: tên, trạng thái, thời hạn; phân trang giữ toàn bộ filter. Album đã hết hạn không xuất hiện ở danh sách sắp hết hạn.
- Tiến trình: nguyên nhân/hướng khắc phục, liên hệ chat, thời điểm tự thử lại; nút thử lại tiếp tục dùng kiểm tra quyền, lượt thử và album hiện có. Không tự khởi chạy lại tất cả lỗi.

## P3: giao diện, SEO, hiệu năng

Kiểm tra desktop và mobile: trang chủ, quyền riêng tư, hỗ trợ, đăng ký, dashboard, danh sách album và album chia sẻ. Không có cuộn ngang hoặc nút bị che; menu, focus bàn phím và thông báo trạng thái vẫn hoạt động. Canonical bỏ tracking query, sitemap không liệt kê album cá nhân; robots chỉ hướng dẫn crawler, quyền truy cập vẫn do server kiểm tra.

Chạy benchmark pipeline có sẵn trên ảnh tổng hợp để kiểm tra xử lý ảnh local:

```powershell
dotnet run --project tools/PhotoPerformanceProbe > artifacts/photo-performance-p0-p3.json
```

Kết quả này không đại diện tốc độ mạng/R2/SQL production. Trên staging đo LCP/INP/CLS và thời gian mở album có 100/1.000/10.000 ảnh; theo dõi số request, bộ nhớ, lỗi tải và thời gian tìm. Không lấy ảnh thực từ album của người dùng để đo nếu chưa được phép.

## Trước phát hành

Xác nhận HTTPS, bucket R2 riêng tư, TTL URL ký, worker dọn album và backup thực tế. Xóa kết quả tìm kiếm không thu hồi ảnh đã tải về; URL ký đã cấp chỉ hết hiệu lực theo TTL hoặc khi object bị xóa. Các thay đổi này chưa deploy, chưa sửa dữ liệu thật hoặc chạy migration.
