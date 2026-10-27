# Trang chủ cho người tham dự và nhiếp ảnh gia

## Nội dung mới

- Hero ưu tiên studio/thợ ảnh với **Xem gói cho studio**, đồng thời giữ lối vào **Tìm ảnh của tôi** cho khách tham dự. Nội dung SEO và bước triển khai được ghi tại [SEO_STUDIO.md](SEO_STUDIO.md).
- Section `#nguoi-tham-du` giải thích khách không cần tài khoản, cách nhận liên kết/QR, tìm bằng ảnh khuôn mặt và tải ảnh khi được cho phép. CTA mở đúng ô album hiện có, không tạo thêm luồng nhận diện.
- Section `#goi-dich-vu` hiển thị các gói `GoiDichVu.DangHoatDong == true` từ database: tên, mô tả, album/tháng, ảnh/album, số ngày lưu tối đa và tính năng tìm khuôn mặt.
- Model gói hiện chưa có giá bán. Theo yêu cầu hiển thị gói dịch vụ, giá ghi **Liên hệ báo giá**; không tự tạo mức tiền, tên gói hoặc hạn mức. Việc cấp/gia hạn gói vẫn do quản trị viên thực hiện; không thêm thanh toán trực tuyến.
- Navigation và footer có liên kết cho cả người tham dự, nhiếp ảnh gia và gói dịch vụ. Các section mới dùng cùng typography, Lenis và reveal hiện có.

## Nguồn dữ liệu và tích hợp

`PublicServicePlansViewComponent` chỉ đọc và chiếu các trường mô tả/hạn mức của gói đang hoạt động. Không trả dữ liệu đăng ký gói, tài khoản hoặc studio. Query dùng AsNoTracking và cancellation 2 giây; database tạm lỗi hoặc chưa có gói đều có trạng thái rỗng rõ ràng. Gói tắt không xuất hiện. Thay đổi gói trong quản trị được phản ánh ở lần tải trang tiếp theo.

CTA tương ứng vai trò: khách tạo tài khoản nhiếp ảnh gia, thợ ảnh xem gói của mình, quản trị viên quản lý gói. Không thay đổi schema, controller nghiệp vụ, quyền truy cập album hoặc luồng đăng nhập.

Trong kiểm tra live, database trả gói **Vip max**: 20 album/tháng, 10.000 ảnh/album, 1.000 ngày lưu, có tìm khuôn mặt. Đây là dữ liệu đã có, không phải dữ liệu mẫu hay giá đề xuất.

## File

- `EventPhotoFinder/Views/Home/Index.cshtml`
- `EventPhotoFinder/Views/Shared/_LayoutGioiThieu.cshtml`
- `EventPhotoFinder/Views/Shared/_HomeAttendees.cshtml`
- `EventPhotoFinder/Views/Shared/_HomeServicePlans.cshtml`
- `EventPhotoFinder/Views/Shared/Components/PublicServicePlans/Default.cshtml`
- `EventPhotoFinder/ViewComponents/PublicServicePlansViewComponent.cs`
- `EventPhotoFinder/ViewModels/PublicServicePlansViewModel.cs`
- `EventPhotoFinder/wwwroot/css/gioi-thieu.css`
- `EventPhotoFinder/wwwroot/js/home-motion.js`: bỏ offset header lặp; Lenis 1.3.26 đã đọc scroll-margin-top từ CSS.
- `EventPhotoFinder.Tests/PublicServicePlansTests.cs`

## Kiểm tra

- Build ứng dụng và tests thành công khi tái sử dụng cấu hình HomeValidation.
- **133 test .NET pass**, không fail/skip, thời gian test 27 giây.
- 4 test mới kiểm tra gói hoạt động/tắt, hạn mức thực, query không tracking, fallback khi database lỗi, hủy request và render Razor homepage với catalog thực trong SQLite.
- home-tests.cjs, home-motion-tests.cjs và gallery-tests.cjs đều pass.
- Trình duyệt live hiển thị được gói từ SQL Server, không có console warning/error trong lượt kiểm tra.
- Kiểm tra 360, 390, 768, 1024, 1440px: không tràn ngang, không cắt headline mới; bảng chuyển thành các nhóm thông tin đọc dọc ở mobile.
- Lượt build đầu thiếu dung lượng ổ đĩa. Đã dọn đúng thư mục build tạm InertiaValidation/AudienceValidation do các lượt kiểm tra tạo ra, giữ nguyên nguồn và tái sử dụng dependencies hiện có. Sau đó chạy lại thành công.
