# Chọn thư mục con Google Drive

Trong Tạo album, dán link thư mục mẹ và chờ dấu kiểm truy cập công khai. Danh sách thư mục con được tải qua SignalR. Bấm tên hoặc tích chọn một thư mục để kiểm tra và mở cấp tiếp theo; tiếp tục mở các nhánh đến khi có thông báo đã đến thư mục cuối. Mỗi nhánh có **Xem thêm thư mục** nếu còn trang dữ liệu.

- Mặc định lấy ảnh trực tiếp trong thư mục mẹ; có thể bỏ chọn mục này.
- Chọn tối đa 50 thư mục ở mọi cấp. Không chọn thư mục nào và bỏ thư mục mẹ thì không thể lưu.
- Tích chọn chỉ lấy ảnh JPEG/PNG trực tiếp trong thư mục đó. Muốn lấy ảnh ở nhánh sâu hơn, mở và chọn chính thư mục chứa ảnh; không tự chọn toàn bộ nhánh hoặc đi theo shortcut.
- Máy chủ kiểm tra lại từng quan hệ cha–con trong đường dẫn từ thư mục mẹ đến thư mục được chọn trước khi lưu. Resource key lấy từ Google Drive, không tin dữ liệu client; đường dẫn lặp hoặc không thuộc nhánh bị từ chối.
- Danh sách nguồn được lưu theo album, giữ nguyên khi đồng bộ lại. Ảnh trùng mã tệp Drive chỉ nhập một lần, hạn mức ảnh/album áp dụng chung cho mọi nguồn.
- Album cũ không có danh sách nguồn tiếp tục lấy ảnh trực tiếp trong thư mục ban đầu.

## Cập nhật cơ sở dữ liệu

Trước khi chạy phiên bản mới trên môi trường triển khai, áp dụng migration `20261016030533_ChonThuMucConDrive` (chỉ thêm cột nullable, giữ dữ liệu album cũ):

```powershell
dotnet ef database update --project EventPhotoFinder --startup-project EventPhotoFinder
```

Chạy lệnh trong môi trường có đúng cấu hình kết nối cơ sở dữ liệu cần cập nhật. Việc tạo migration trong mã nguồn không tự cập nhật database của VPS.

Tính năng mở cây thư mục nhiều cấp dùng lại cột JSON của migration này, không cần migration hay câu SQL bổ sung.
