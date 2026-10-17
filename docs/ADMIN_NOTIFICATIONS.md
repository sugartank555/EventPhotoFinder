# Cảnh báo trực tiếp trên menu quản trị

Hai huy hiệu trên layout Admin:

- **Tin nhắn thợ ảnh:** tổng số tin nhắn từ photographer chưa được quản trị viên hiện tại đọc. Tin trả lời của quản trị viên không tăng số đếm.
- **Yêu cầu đăng ký:** số yêu cầu đang chờ tư vấn mà quản trị viên hiện tại chưa mở chi tiết. Hủy hoặc chốt giá yêu cầu làm yêu cầu đó rời nhóm cảnh báo mới, kể cả chưa mở xem.

Huy hiệu ẩn khi bằng 0, hiển thị `99+` khi vượt 99; nhãn hỗ trợ đọc màn hình và tooltip giữ số thực.

## Socket và trạng thái đã đọc

- Dùng lại `/hubs/chat`. Trang có chat dùng kết nối chat; các trang quản trị khác dùng kết nối presence của layout.
- `MessageReceived` (bao gồm tin tạo/chốt/hủy/cấp gói của luồng đăng ký) kích hoạt truy vấn lại số tuyệt đối qua `AdminNotifications`. Không cộng số tại trình duyệt, vì sự kiện có thể được gửi lặp.
- `ReadConversation(photographerId, throughId)` chỉ nhận mốc tin nhắn tồn tại trong đúng cuộc trò chuyện, và chỉ dịch mốc đọc về phía trước. Client chỉ xác nhận khi trang đang hiển thị và đang xem phần cuối cuộc trò chuyện; cuộn lên lịch sử không đánh dấu tin mới đã đọc.
- `ReadRegistration(requestId)` đánh dấu riêng yêu cầu đang mở chi tiết. Xem danh sách không tự đánh dấu tất cả yêu cầu đã đọc. Trang mở trong tab ẩn chỉ đánh dấu khi tab được hiển thị.
- Hai phương thức đánh dấu phát `AdminNotificationsChanged` đến các kết nối của cùng tài khoản để cập nhật các tab khác. Các quản trị viên có trạng thái đã đọc độc lập.
- Sau reconnect, trở lại tab hoặc khôi phục trang, client lấy lại số từ máy chủ. Bỏ qua phản hồi cũ và hủy bộ hẹn giờ khi rời trang. Lỗi tạm thời không xóa số đếm đã biết.
- Mỗi lần gọi hub đều kiểm tra tài khoản còn hoạt động, vai trò và phiên bản xác thực. Photographer không được truy vấn hoặc thay đổi số liệu quản trị.

## Database và triển khai

Migration `20261017081141_TrangThaiDocThongBao` thêm `TrangThaiDocChat` và `YeuCauGoiDaXem`.

Chạy `deploy/sql/admin-notifications.sql` **sau** migration đăng ký gói `20261017071913_ThemYeuCauDangKyGoi`, trước khi triển khai ứng dụng mới. Hoặc dùng EF Core cập nhật tới migration mới nhất với kết nối đúng database.

Không có dữ liệu đã đọc cũ để chuyển đổi: lịch sử tin nhắn hiện có ban đầu được tính là chưa đọc cho tới khi quản trị viên mở cuộc trò chuyện. Không xóa hay sửa nội dung tin nhắn, đơn đăng ký hoặc gói đã cấp.

## Kiểm tra

- `ChatNotificationsTests.cs`: đếm, phân quyền, chống mốc đọc giả, lưu qua phiên và độc lập giữa quản trị viên.
- `ChatSocketTests.cs`: truyền tin thật bằng WebSocket, tăng số khi tạo đơn, đồng bộ hai tab sau đánh dấu đã đọc và cách ly photographer.
- `Client/admin-notifications-tests.cjs`: số tuyệt đối, sự kiện lặp, phản hồi trễ, reconnect, tab ẩn, BFCache, đánh dấu đơn và dùng lại socket.
- `Client/chat-read-notifications-tests.cjs`: chỉ đánh dấu tin khi hiển thị phần cuối cuộc trò chuyện.
