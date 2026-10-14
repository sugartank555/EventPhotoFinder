# Live chat giữa thợ ảnh và quản trị viên

- Thợ ảnh: `/Photographer/Chat`, mục **Chat hỗ trợ** trong menu.
- Quản trị viên: `/Admin/Chat`, mục **Tin nhắn thợ ảnh**. Tìm theo tên/email để bắt đầu hoặc tiếp tục trao đổi.
- Các admin dùng chung hộp thư; tin nhắn hiển thị tên người trả lời. Không yêu cầu gói dịch vụ đang hoạt động.
- SignalR tại `/hubs/chat` dùng cookie đăng nhập, ưu tiên WebSocket và có fallback SSE/long polling. Client tự kết nối lại, tải lại 50 tin mới nhất; nút xem tin trước tải thêm lịch sử.
- SQL Server lưu bảng `TinNhanChat`. Giới hạn 2.000 ký tự/tin và 30 tin/phút/tài khoản; mã yêu cầu duy nhất giúp gửi lại sau khi mất phản hồi không tạo tin trùng.
- Chỉ thợ ảnh đang hoạt động và admin được truy cập. Server kiểm tra tài khoản, vai trò và phiên xác thực ở từng thao tác; phiên bị thu hồi không nhận tin mới. Nội dung được hiển thị dưới dạng văn bản.
- Danh sách admin tải tối đa 100 tài khoản theo tin nhắn gần nhất; tìm kiếm để truy cập tài khoản ngoài danh sách. Dấu “mới” chỉ phản ánh tin nhận trong phiên mở trang hiện tại.

## Cập nhật database

Chạy trong thư mục repository với connection string của database đích được cấu hình qua `ConnectionStrings__DefaultConnection`:

```powershell
dotnet ef database update --project EventPhotoFinder
```

Migration `ThemLiveChat` chỉ thêm bảng và index. Có thể tạo SQL để xem trước khi cập nhật VPS:

```powershell
dotnet ef migrations script DuoiLinkChiaSeAlbum ThemLiveChat --project EventPhotoFinder --output artifacts/live-chat.sql
```

## IIS

Bật **WebSocket Protocol** trong IIS Role Services, giữ HTTPS và Maximum Worker Processes = 1 như cấu hình triển khai hiện tại. Reverse proxy cần chuyển tiếp WebSocket và giữ đúng scheme/host để kiểm tra Origin. Nhiều instance cần SignalR backplane hoặc Azure SignalR cùng sticky sessions; cấu hình hiện tại dành cho một instance.

Thư viện client `@microsoft/signalr` 8.0.17 nằm tại `wwwroot/lib/signalr`, kèm giấy phép MIT; không phụ thuộc CDN lúc sử dụng.

Thông báo Gmail khi admin offline: xem [CHAT_EMAIL.md](CHAT_EMAIL.md). Cần migration `ThongBaoEmailChat`, cấu hình SMTP trên VPS và bản code mới.

Tài liệu SignalR: https://learn.microsoft.com/aspnet/core/signalr/javascript-client?view=aspnetcore-8.0
