# Cuộn quán tính và nội dung tiếng Việt cho trang chủ CDShot

## Thay đổi

- `EventPhotoFinder/Views/Home/Index.cshtml`: chuyển headline, nhãn section, hướng dẫn và chú thích sang tiếng Việt; mỗi dòng headline có mặt nạ riêng; ba ảnh editorial có khung reveal, chỉ hai ảnh được đánh dấu parallax.
- `EventPhotoFinder/Views/Shared/_LayoutGioiThieu.cshtml`: tải các thư viện và motion script riêng cho trang chủ; hoàn thiện nội dung tiếng Việt; đánh dấu menu là vùng cuộn tự nhiên.
- `EventPhotoFinder/wwwroot/css/gioi-thieu.css`: typography lớn hơn, khoảng cách section rộng hơn, mặt nạ có khoảng đệm cho dấu tiếng Việt, khung ảnh và chế độ giảm chuyển động.
- `EventPhotoFinder/wwwroot/js/home-motion.js`: vòng đời Lenis, điều hướng anchor, reveal GSAP, parallax giới hạn và phục hồi khi trở lại trang từ BFCache.
- `EventPhotoFinder/wwwroot/js/gioi-thieu.js`: phối hợp menu/anchor với Lenis, tránh reveal trùng, dịch thông báo lỗi mở album.
- `EventPhotoFinder/wwwroot/lib/lenis/`: Lenis 1.3.26, CSS khuyến nghị và giấy phép MIT.
- `EventPhotoFinder/wwwroot/lib/gsap/`: GSAP 3.14.2 và thông tin giấy phép tiêu chuẩn miễn phí; giữ nguyên copyright header của bản phân phối.
- `EventPhotoFinder.Tests/Client/home-motion-tests.cjs`: kiểm tra phạm vi trang chủ, chuyển đổi desktop/mobile/reduced-motion, menu, vùng modal, anchor và vòng đời BFCache.

## Thông số

Lenis dùng `lerp: 0.07`, `wheelMultiplier: 0.8`, `smoothWheel: true`, `syncTouch: false`. Lenis chỉ được khởi tạo khi màn hình từ 1024px, có pointer chính xác và hover, đồng thời người dùng không yêu cầu giảm chuyển động. Chế độ mobile/tablet và reduced motion dùng cuộn gốc của trình duyệt. Vị trí scroll vẫn thuộc document; không biến toàn bộ trang thành một lớp transform.

Headline trượt 85px lên vị trí gốc, duration 1.15 giây, stagger 0.16 giây và easing GSAP `power3.out`. Nội dung đi kèm trượt 65px trong 1.05 giây. Ảnh mở bằng clip-path trong 1.2 giây, scale từ 1.08 về 1 trong 1.3 giây. Các hiệu ứng chạy một lần; không khởi động lại khi cuộn lên xuống. IntersectionObserver kích hoạt reveal. Không sử dụng ScrollTrigger, nên không có một vòng scroll trigger riêng cần đồng bộ.

Chỉ hai ảnh có parallax, giới hạn ±22px; chỉ cập nhật ảnh nằm trong viewport. Việc đọc kích thước và ghi transform được tách theo lượt, với RAF chỉ được lên lịch khi có chuyển động. Mobile không có parallax. Lenis dừng khi mở menu và tiếp tục khi đóng; dialog, role dialog và các vùng `data-lenis-prevent` được loại khỏi cuộn quán tính.

Anchor desktop dùng `Lenis.scrollTo` với khoảng đệm header 104px và giữ hash/focus. Các liên kết có Ctrl/Cmd/Shift/Alt, target hoặc download giữ hành vi trình duyệt. CTA mở album vẫn đi qua cùng kiểm tra token/slugs và quyền truy cập của backend. Không có scroll snap, không khóa trang trong lúc reveal và không gọi API nhận diện để trình diễn.

CSS không ẩn nội dung mặc định. Mask/reveal chỉ được chuẩn bị khi GSAP và IntersectionObserver hoạt động. Khi bật reduced motion, các tween bị hủy, inline transform/opacity/clip-path được dọn và Lenis bị hủy. Thư viện được phục vụ từ website với phiên bản cố định, không gọi CDN khi người dùng mở trang.

## Kiểm tra

- Build cấu hình InertiaValidation: thành công, 0 warning, 0 error.
- Kiểm tra JavaScript: home-motion-tests, home-tests và gallery-tests đều pass.
- Trình duyệt ở 360, 390, 768, 1024 và 1440px: không tràn ngang, không có dòng headline bị cắt hoặc tự xuống thêm dòng. Chế độ native ở 360/390/768, inertia ở 1024/1440 trên máy kiểm tra có chuột.
- Sau một thao tác cuộn duy nhất, các mẫu vị trí tăng 44.8 → 84.8 → 123.2 → 158.4px mà không có thao tác cuộn bổ sung; header vẫn ở top 0px. Đây là bằng chứng chuyển động tiếp tục với quán tính.
- Anchor cập nhật hash và trượt qua nhiều vị trí, không nhảy ngay đến section. Menu desktop 1024px chuyển Lenis sang stopped khi mở, bỏ stopped khi đóng bằng Escape.
- Kiểm tra console không có warning/error trong các lượt đã quan sát. Kiểm tra glyph và mặt nạ tiếng Việt qua screenshot desktop/mobile.
- Khung ảnh sau reveal có clip-path inset(0%), opacity 1 và scale 1; ảnh parallax có dịch chuyển khoảng -10.8px khi đi vào vùng đọc. Trang đăng nhập giữ antiforgery token và không tải Lenis, GSAP hay home-motion.js.
- Reduced-motion và BFCache được kiểm tra bằng fixture JavaScript; không thay đổi thiết lập hệ điều hành của người dùng. Reduced-motion không được mô phỏng bằng công cụ trình duyệt trong phiên này.

Không sửa controller, model, database, xác thực, gallery, lightbox hay khu vực quản trị. Các thư viện motion chỉ nằm trong layout trang chủ. Bộ test nghiệp vụ .NET đã pass 129 test ở lượt redesign trước; lượt này chạy build và các test JavaScript liên quan, không chạy lại bộ nghiệp vụ khi backend không thay đổi.
