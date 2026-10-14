# Reload liên tiếp trên trang album người tham gia

Trang album dùng hàng đợi thumbnail: tối đa 3 request ảnh đồng thời trên màn hình nhỏ (6 trên desktop), chỉ tải ảnh gần vùng đang xem. URL vẫn đi qua endpoint có kiểm tra quyền của album. HTML không khởi động 48 request ảnh trước khi script có thể kiểm soát; nếu JavaScript tắt, dùng ảnh lazy-load trong `noscript`.

Khi chuyển trang/reload (`pagehide`), hủy nguồn ảnh còn tải, dừng hàng đợi, xóa timer và abort request tiến độ. Khi trở lại qua Back/Forward cache, khởi động lại một hàng đợi có giới hạn. Kết quả tiến độ cũ không được cập nhật vào phiên trang đã khôi phục. Ảnh có width/height để giữ chỗ trước khi tải.

Thumbnail chờ quá 20 giây giải phóng slot và hiện nút thử lại; không tự lặp tải gây bão request. Bản sửa không thay schema/database hoặc cấu hình TLS. Deploy code và kiểm tra lại trên iPhone bằng hai lần reload nhanh trong lúc ảnh đang tải, cùng thao tác Back/Forward, lọc selfie và tải ảnh.

Các test JavaScript kiểm tra hàng đợi, giới hạn đồng thời, hủy khi reload, timeout, retry, phản hồi cũ và phục hồi từ Back/Forward. Chưa xác nhận bản sửa loại bỏ lỗi 421 trên iPhone thực tế. Nếu CDN trả 421 cho HTML/CSS trước khi JavaScript chạy, cần xử lý Host/SNI hoặc giao thức kết nối tại CDN; mã của trang không thể can thiệp vào request điều hướng do nút reload của trình duyệt tạo ra.
