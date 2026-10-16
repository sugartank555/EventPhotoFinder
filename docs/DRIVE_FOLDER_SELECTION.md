# Chọn thư mục con Google Drive

Trong Tạo album, dán link thư mục mẹ và chờ dấu kiểm truy cập công khai. Danh sách thư mục con trực tiếp được tải qua SignalR. Dùng **Xem thêm thư mục** nếu danh sách còn trang tiếp theo.

- Mặc định lấy ảnh trực tiếp trong thư mục mẹ; có thể bỏ chọn mục này.
- Chọn tối đa 50 thư mục con. Không chọn thư mục nào và bỏ thư mục mẹ thì không thể lưu.
- Ảnh JPEG/PNG trực tiếp trong các thư mục được chọn được gộp vào một album. Không tự duyệt sâu thêm hoặc đi theo shortcut.
- Máy chủ kiểm tra lại các ID được chọn có trong danh sách con của thư mục mẹ trước khi lưu; resource key lấy từ Google Drive, không tin dữ liệu client.
- Danh sách nguồn được lưu theo album, giữ nguyên khi đồng bộ lại. Ảnh trùng mã tệp Drive chỉ nhập một lần, hạn mức ảnh/album áp dụng chung cho mọi nguồn.
- Album cũ không có danh sách nguồn tiếp tục lấy ảnh trực tiếp trong thư mục ban đầu.

## Cập nhật cơ sở dữ liệu

Trước khi chạy phiên bản mới trên môi trường triển khai, áp dụng migration `20261016030533_ChonThuMucConDrive` (chỉ thêm cột nullable, giữ dữ liệu album cũ):

```powershell
dotnet ef database update --project EventPhotoFinder --startup-project EventPhotoFinder
```

Chạy lệnh trong môi trường có đúng cấu hình kết nối cơ sở dữ liệu cần cập nhật. Việc tạo migration trong mã nguồn không tự cập nhật database của VPS.
