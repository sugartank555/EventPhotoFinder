# CDSHOT — rà soát và cải tiến website

Ngày rà soát: 14/10/2026. Nguồn yêu cầu là ảnh tổng quan kế hoạch P0–P3; ảnh không cung cấp sheet Backlog, QA hoặc mockup cụ thể. Các thay đổi dưới đây dựa trên hành vi đã xác minh trong mã nguồn, không giả định nội dung các sheet còn thiếu.

## Kết quả triển khai

| Ưu tiên | Phát hiện | Thay đổi / bằng chứng |
|---|---|---|
| P0 | `/Home/Privacy` còn nội dung mẫu tiếng Anh | Nội dung tiếng Việt mô tả selfie, vector truy vấn, kết quả, ảnh album, cookie, lưu trữ và cách liên hệ studio; có liên kết từ các biểu mẫu tìm ảnh và album chia sẻ. |
| P0 | Bỏ lọc thay cookie nhưng giữ snapshot cũ trên máy chủ | Thay kết quả hoặc bỏ lọc thu hồi snapshot cũ; nút POST “Xóa kết quả tìm kiếm” có CSRF, giữ quyền mở album đã xác thực, chặn cookie cũ truy cập ảnh chỉ được cấp qua tìm kiếm. |
| P0 | Bộ đệm ảnh và vector truy vấn chưa được chủ động xóa | `SelfieAnalysis` xóa các bộ đệm do nó tạo ngay sau phân tích, cả khi lỗi; xóa vector truy vấn khi kết thúc tìm kiếm. Giữ giới hạn upload 200 MB hiện có; không thay quy trình lưu vector album. Không cam kết xóa mọi bản sao ở runtime/native hay bộ đệm multipart của framework. |
| P0 | POST đăng nhập/đăng ký chưa giới hạn tần suất | Tối đa 10 POST mỗi phút theo IP, chung cho hai biểu mẫu tài khoản; HTTP 429 có Retry-After và hướng dẫn thử lại. GET vẫn sử dụng được. |
| P1 | Đồng ý tìm ảnh chỉ nói về quyền sử dụng | Đồng ý rõ mục đích xử lý khuôn mặt trong album, liên kết thông tin xử lý dữ liệu, không chọn sẵn. |
| P1 | Kết quả trống chưa phân biệt thiếu dữ liệu nhận diện | Kiểm tra dữ liệu index đúng model/pipeline, thông báo studio chưa chuẩn bị xong; hướng dẫn thử ảnh rõ hơn khi có index và giải thích khả năng nhầm/bỏ sót. |
| P2 | Dashboard chưa hiển thị hàng đợi và tác vụ đang chạy | Bổ sung số chờ/đang chạy/lỗi cùng liên kết lọc trực tiếp; các truy vấn chỉ lấy studio hiện tại. |
| P3 | Layout trang chủ dùng lại cho trang riêng tư gây lỗi JS do thiếu form mở album | Khởi tạo form khi có mặt, giữ hoạt động menu và các phần còn lại; thêm regression check vào CI. |

## Những cơ chế hiện có đã rà soát

- Album công khai kiểm tra hạn truy cập, trạng thái xóa, studio còn hoạt động, mật khẩu và quyền tải trước khi cấp ảnh; re-check quyền sau khi lấy ảnh.
- Phân quyền studio, kiểm tra phiên bản xác thực và CSRF đã được dùng ở các controller photographer.
- Ảnh chia sẻ và các trang studio dùng `no-store`, `no-referrer`; dữ liệu khuôn mặt không nằm trong response kết quả.
- Kết quả tìm kiếm có giới hạn bộ nhớ, idle timeout 30 phút và absolute expiry; không lưu selfie/vector truy vấn trong snapshot.
- Trang chủ đã có hai CTA cho khách dự sự kiện và studio, mở album bằng link/mã, từ chối URL ngoài website; gói dịch vụ lấy từ database, không hardcode bảng giá.
- Gallery đã có tải ảnh theo nhu cầu, giới hạn tải đồng thời, phân trang, xử lý reload/BFCache và quyền tải ảnh gốc.
- Dọn album đã xóa ảnh/vector với retry; bản gốc trên Google Drive không thuộc tác vụ dọn.

## Nghiệm thu

Các test bổ sung kiểm tra xóa bộ đệm thành công/khi lỗi, từ chối upload vượt giới hạn trước phân tích, thu hồi cookie cũ, bảo vệ mật khẩu/CSRF, không xóa snapshot khác, số tác vụ theo studio, trang riêng tư và thông báo index, giới hạn thử đăng nhập. Chạy:

```powershell
dotnet test EventPhotoFinder.Tests/EventPhotoFinder.Tests.csproj --no-restore --verbosity minimal
node --test EventPhotoFinder.Tests/Client/*.cjs
```

Trước phát hành, nghiệm thu trên staging bằng dữ liệu đại diện: điện thoại/desktop, album có/không mật khẩu, xem toàn bộ/chỉ kết quả, index chưa sẵn sàng, tải ảnh/ZIP và xóa kết quả ở nhiều tab. Cần kiểm tra layout trên trình duyệt thực; test server render Razor không thay thế kiểm tra hình ảnh. Xác nhận cấu hình HTTPS/proxy lấy đúng IP để giới hạn tần suất không gom mọi khách thành IP proxy. Xác nhận bucket R2 riêng tư, TTL link ký và worker dọn album hoạt động.

## Hạng mục cần thông tin triển khai

| Ưu tiên | Hạng mục | Lý do chưa chốt |
|---|---|---|
| P0 | Đơn vị vận hành, địa chỉ tiếp nhận yêu cầu, chính sách backup và thời hạn dữ liệu ngoài album | Chưa có thông tin doanh nghiệp/hạ tầng để công bố chính xác; trang riêng tư hiện mô tả hoạt động kỹ thuật. Nội dung pháp lý cần chuyên môn rà soát trước phát hành. |
| P0 | Chính sách mật khẩu tài khoản | Mã và test hiện chủ động chấp nhận mật khẩu không giới hạn độ dài tối thiểu; chưa thay chính sách đăng ký trong lần cải tiến này. |
| P1 | Đánh giá độ chính xác nhận diện | Cần tập ảnh thực đã được phép sử dụng để đo tỷ lệ nhầm/bỏ sót; không thay ngưỡng theo cảm tính. |
| P3 | SEO/canonical/sitemap và hiệu năng production | Cần hostname chính thức, đo dữ liệu truy cập và album thực. Không công bố số hiệu năng khi chưa đo. |

Các thay đổi được thực hiện trong mã nguồn local; chưa triển khai lên VPS, chưa chạy migration hoặc tác động album thật.
