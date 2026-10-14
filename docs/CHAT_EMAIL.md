# Thông báo Gmail khi admin offline

Admin được coi là online khi có kết nối SignalR trên bất kỳ trang nào của website: trang quản trị, trang chủ hoặc trang tài khoản. Các layout mở kết nối nền chỉ với tài khoản admin; trang chat dùng luôn kết nối sẵn có. Nhiều tab được theo dõi riêng. Sau khi tab đóng có 20 giây chờ để việc chuyển trang không gây báo offline nhầm. Khi mạng mất, trạng thái offline được nhận sau khi SignalR phát hiện kết nối đã mất cộng khoảng chờ này.

Khi thợ ảnh gửi tin nhắn mới và không có admin hợp lệ online, hệ thống ghi yêu cầu email cùng tin nhắn. Các phiên admin đã bị thu hồi/khóa không ngăn thông báo. Tin admin gửi và việc gửi lại cùng mã yêu cầu không tạo yêu cầu email mới. Khi `ChatEmail:Enabled` tắt, các tin mới không được xếp hàng email.

Worker kiểm tra mỗi 10 giây, gửi tới địa chỉ cấu hình `To`. Email có tên/email thợ ảnh, đoạn xem trước tối đa 300 ký tự, thời gian Việt Nam và link hộp thư. Gộp tối đa 100 tin đang chờ của cùng thợ ảnh; mỗi thợ ảnh có khoảng cách email tối thiểu 5 phút, các tin trong khoảng đó được giữ chờ cho email sau. Không chờ SMTP trong quá trình gửi chat.

Hàng chờ được lưu trong database, tiếp tục sau khi restart. Lỗi SMTP được thử lại tối đa 10 lần, giãn cách 2, 4, 8… tối đa 60 phút; log chỉ ghi ID tin, loại lỗi và số lần thử. Sau 10 lần, kiểm tra cấu hình SMTP rồi có thể đặt lại `EmailSoLanThu=0`, `EmailThuLaiLuc=NULL` cho những tin `EmailChoGui=1`. Cơ chế SMTP có thể gửi trùng nếu máy chủ đã nhận email nhưng kết nối bị ngắt trước khi website nhận phản hồi; Message-ID cố định theo tin mới nhất của đợt gửi.

## Cấu hình trên VPS

1. Chạy script `docs/chat-email-vps.sql` trong SSMS trên database `EventPhotoFinderDb` (sau migration live chat trước đó). Script chỉ thêm bốn cột và index; tin cũ không tự tạo email.
2. Deploy bản code mới.
3. Thêm mục sau **bên trong object JSON hiện có** của `C:\EventPhotoFinder\config\production.json`, thay các giá trị mẫu:

```json
"ChatEmail": {
  "Enabled": true,
  "Host": "smtp.gmail.com",
  "Port": 587,
  "Username": "gmail-gui@gmail.com",
  "Password": "MAT_KHAU_UNG_DUNG_GMAIL",
  "From": "gmail-gui@gmail.com",
  "To": "gmail-nhan@gmail.com",
  "PublicBaseUrl": "https://ten-mien-website-cua-ban",
  "CooldownMinutes": 5
}
```

`Username`/`From` là tài khoản gửi, `To` là Gmail nhận thông báo; có thể dùng cùng một địa chỉ. Gmail SMTP dùng STARTTLS với port 587 (hoặc SSL với port 465). Với cách đăng nhập này, bật xác minh 2 bước và tạo **App Password** cho tài khoản Gmail gửi, rồi nhập App Password vào cấu hình riêng của VPS. Không đưa mật khẩu vào source/GitHub hoặc gửi trong chat. Google có thể không cung cấp App Password cho một số loại tài khoản/chính sách bảo mật; khi đó dùng nhà cung cấp SMTP hỗ trợ tài khoản của bạn.

Google hướng dẫn SMTP: https://support.google.com/mail/answer/7104828

Google hướng dẫn App Password: https://support.google.com/accounts/answer/185833

4. Recycle application pool `EventPhotoFinder` để đọc cấu hình mới. Khi bật email, cấu hình phải có địa chỉ gửi/nhận hợp lệ, thông tin SMTP và URL HTTPS; cấu hình thiếu sẽ báo lỗi lúc khởi động. Nếu chưa có thông tin Gmail, giữ `Enabled=false`.
5. Đóng mọi tab admin, chờ hơn 20 giây, đăng nhập thợ ảnh trên trình duyệt riêng rồi gửi một tin mới. Email thường được xử lý trong khoảng 10 giây, trừ khi đang cooldown hoặc phải thử lại. Kiểm tra Spam nếu không thấy email. Thử lại khi admin mở trang bất kỳ: tin mới không tạo email.

Không cần kết nối tài khoản Gmail vào Codex. SMTP chỉ chạy trên VPS sau khi được cấu hình. Các test tự động dùng sender giả, không gửi email thật.

Theo cấu hình IIS hiện tại, chỉ chạy một instance/một worker process. Nếu mở rộng nhiều máy chủ, cần chia sẻ presence và thêm cơ chế claim/lease cho hàng chờ email trước khi chạy worker trên nhiều instance.
