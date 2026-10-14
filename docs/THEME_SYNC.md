# Đồng bộ giao diện CDShot

## Phạm vi

- Be Vietnam Pro 400/500/600/700 dùng cho chữ giao diện; Cormorant Garamond italic 400 dùng cho chữ nhấn ở trang chủ và tài khoản.
- Font WOFF2 tự lưu trong `EventPhotoFinder/wwwroot/fonts`, tổng khoảng 262 KB. Các bộ ký tự tải theo unicode-range, font-display swap; không gọi Google Fonts lúc chạy.
- `cdshot-fonts.css` khai báo font. `cdshot-theme.css` là lớp giao diện dùng chung, tải sau CSS từng khu vực.
- Áp dụng cho `_LayoutGioiThieu`, `_LayoutTaiKhoan`, `_Layout`, `_LayoutThoAnh`, `_LayoutAdmin` và trang album chia sẻ `AlbumChiaSe/Index`.
- Trang chủ và layout công khai có Đăng nhập cạnh Bắt đầu ngay, dẫn đến đăng ký. Các nút dành cho tài khoản nhiếp ảnh gia/quản trị trên trang chủ được giữ nguyên.
- Nền kem, chữ tối, kiểu nút, trường nhập, bảng, thẻ và thanh điều hướng thống nhất. Trang tài khoản dùng ảnh nhiếp ảnh và chữ nhấn giống trang chủ. Trang lỗi được Việt hóa.
- Không đổi nghiệp vụ, phân quyền, backend, lightbox hoặc cuộn tự nhiên trong các trang quản lý.

## Nguồn font

Fontsource `@fontsource/be-vietnam-pro@5.3.0` và `@fontsource/cormorant-garamond@5.3.0`, tải từ jsDelivr. Giấy phép OFL kèm trong thư mục fonts.

## Kiểm tra

- .NET: `dotnet test EventPhotoFinder.Tests/EventPhotoFinder.Tests.csproj --no-restore -c HomeValidation`.
- JavaScript: home-tests.cjs, home-motion-tests.cjs, gallery-tests.cjs.
- Trình duyệt: trang chủ desktop 1440 px, mobile 390 px, menu mobile, điều hướng Bắt đầu ngay, đăng nhập và đăng ký; kiểm tra font thực tế và chiều rộng trang không tràn.
- Chưa kiểm tra trực quan các trang cần đăng nhập bằng tài khoản thật. Các kiểm thử tích hợp vẫn render các luồng quản trị/nhiếp ảnh gia/album chia sẻ.
- Album chia sẻ trên database thật đang báo lỗi SQL thiếu cột `DuoiLinkChiaSe`; không thay đổi schema trong nhiệm vụ giao diện này.
