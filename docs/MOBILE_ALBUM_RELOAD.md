# Reload liên tiếp trên trang album người tham gia

Trang album dùng hàng đợi thumbnail: tối đa 3 request ảnh đồng thời trên màn hình nhỏ (6 trên desktop), chỉ tải ảnh gần vùng đang xem. URL vẫn đi qua endpoint có kiểm tra quyền của album. HTML không khởi động 48 request ảnh trước khi script có thể kiểm soát; nếu JavaScript tắt, dùng ảnh lazy-load trong `noscript`.

Khi chuyển trang/reload (`pagehide`), hủy nguồn ảnh còn tải, dừng hàng đợi, xóa timer và abort request tiến độ. Khi trở lại qua Back/Forward cache, khởi động lại một hàng đợi có giới hạn. Kết quả tiến độ cũ không được cập nhật vào phiên trang đã khôi phục. Ảnh có width/height để giữ chỗ trước khi tải.

Thumbnail chờ quá 20 giây giải phóng slot và hiện nút thử lại; không tự lặp tải gây bão request. Bản sửa không thay schema/database hoặc cấu hình TLS. Deploy code và kiểm tra lại trên iPhone bằng hai lần reload nhanh trong lúc ảnh đang tải, cùng thao tác Back/Forward, lọc selfie và tải ảnh.

Các test JavaScript kiểm tra hàng đợi, giới hạn đồng thời, hủy khi reload, timeout, retry, phản hồi cũ và phục hồi từ Back/Forward. Chưa xác nhận bản sửa loại bỏ lỗi 421 trên iPhone thực tế. Nếu CDN trả 421 cho HTML/CSS trước khi JavaScript chạy, cần xử lý Host/SNI hoặc giao thức kết nối tại CDN; mã của trang không thể can thiệp vào request điều hướng do nút reload của trình duyệt tạo ra.

## Trang đăng nhập

Form đăng nhập dùng một request POST có token chống CSRF và `Accept: application/json`. Khóa nút khi đang gửi để chặn bấm liên tiếp; hủy request sau 30 giây hoặc khi `pagehide`. Lỗi xác thực/kết nối hiển thị tại form và mở lại nút để thử lại. Phản hồi từ vòng đời trang cũ không được chuyển hướng sau khi trang đã khôi phục từ Back/Forward cache.

Đăng nhập thành công vẫn dùng cookie xác thực hiện có; phản hồi JSON chỉ chứa đường dẫn nội bộ, client chuyển bằng `location.replace` để không có POST trong lịch sử điều hướng. Khi JavaScript không hoạt động, form POST HTML/303 truyền thống vẫn được hỗ trợ. Controller tài khoản trả `Cache-Control: no-store`; query đăng nhập nhận cancellation token. Ảnh trang trí trên trang tài khoản được lazy-load ở mức ưu tiên thấp.

Kiểm thử `login-lifecycle-tests.cjs` kiểm tra bấm trùng, timeout, mất mạng, reload, Back/Forward và từ chối chuyển hướng ra ngoài. Các test .NET kiểm tra JSON, cookie xác thực, lỗi mật khẩu, cache và luồng HTML/303 hiện có. Không có migration database cho bản sửa này.

## Các trang còn lại

Các layout trang chủ, trang tài khoản, trang chung, admin, photographer và trang album công khai dùng `page-lifecycle.js` để chặn POST trùng sau khi validation/confirmation đã chấp nhận. Giữ giá trị của nút submit có tên, không khóa input, không tự gửi lại thao tác thay đổi dữ liệu. Khi trở lại từ Back, trạng thái pending được khôi phục. Các form đăng nhập/chat có logic riêng; form tải ZIP được miễn vì phản hồi tải file không điều hướng khỏi trang.

Trang quản lý ảnh, chi tiết album và kết quả khuôn mặt của photographer dùng cùng hàng đợi thumbnail có giới hạn, với fallback noscript. Polling tiến độ studio được abort khi rời trang và bỏ phản hồi thuộc vòng đời cũ. Selfie đang chuẩn bị ảnh không được gửi tiếp sau pagehide hoặc thay file; các lượt chuẩn bị trùng được chặn. Lightbox giải phóng ảnh đang tải và ảnh prefetch khi đóng/rời trang. Camera đã dừng track và giải phóng preview khi trang ẩn hoặc rời đi.

Chat và trạng thái admin online dùng chung quản lý kết nối: dừng socket trên pagehide, xóa timer reconnect, chờ socket cũ đóng trước khi phục hồi, không tạo socket thứ hai khi đã connected. Callback từ phiên trang cũ không xóa draft tin nhắn mới. Trang chủ dừng animation frame và observer khi rời trang, khôi phục khi quay lại.

CI chạy thêm test POST guard, socket lifecycle, studio polling, home motion và selfie camera. Các thay đổi bảo vệ hoạt động trong trang; không thể bảo đảm loại bỏ lỗi 421 nếu CDN từ chối HTML/CSS trước khi mã JavaScript chạy.
