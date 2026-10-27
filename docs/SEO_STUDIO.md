# SEO cdshot.id.vn — thu hút studio và thợ ảnh

## Mục tiêu và phạm vi hiện tại

Chuyển khách truy cập tìm kiếm thành tài khoản studio/thợ ảnh, sau đó thành đăng ký gói dịch vụ. Thương hiệu hiển thị là CDShot, tên miền là https://cdshot.id.vn.

Đã tối ưu trong mã nguồn: tiêu đề và mô tả trang chủ; H1 mô tả quản lý album cho studio/thợ ảnh; nội dung giới thiệu tính năng; nút xem gói và đăng ký; câu hỏi thường gặp của studio; dữ liệu có cấu trúc WebSite và thông tin chia sẻ mạng xã hội. Sitemap, canonical và robots.txt đã có từ trước. Các thay đổi chỉ có hiệu lực trên website sau khi triển khai.

## Từ khóa khởi đầu

Đây là giả thuyết theo chức năng sản phẩm, chưa có số liệu về lượng tìm kiếm hoặc độ cạnh tranh.

| Ý định tìm kiếm | Cụm từ đề xuất | Nội dung phục vụ |
| --- | --- | --- |
| Tìm công cụ cho studio | phần mềm quản lý album ảnh cho studio; phần mềm quản lý ảnh cho thợ ảnh | Trang chủ và bảng gói đang hoạt động |
| Gửi ảnh cho khách | chia sẻ album ảnh cho khách; gửi ảnh sự kiện bằng mã QR | Hướng dẫn thực tế từ nhập ảnh đến gửi liên kết/QR |
| Tìm hiểu tính năng | tìm ảnh sự kiện bằng khuôn mặt | Bài giải thích quy trình, gói hỗ trợ và giới hạn kết quả |
| Tìm theo thương hiệu | CDShot; CDShot studio | Trang chủ, hỗ trợ và hướng dẫn đăng ký |

## Các bước đưa lên website và Google

Làm theo [DOMAIN_MIGRATION.md](DOMAIN_MIGRATION.md) để trỏ DNS, thêm IIS/HTTPS và chuyển liên kết cũ sang cdshot.id.vn trước khi gửi sitemap mới.

1. Triển khai bản đã kiểm tra bằng quy trình hiện có của dự án. Giữ `Photographer:PublicBaseUrl` là `https://cdshot.id.vn` trong cấu hình production.
2. Kiểm tra khi chưa đăng nhập: `/`, `/robots.txt`, `/sitemap.xml` trả về HTTP 200 qua HTTPS. Xác nhận title, description và canonical trong HTML thực tế; sitemap phải trỏ đúng tên miền. Chạy PageSpeed Insights trên thiết bị di động để có số liệu hiệu năng trước khi quyết định tối ưu thêm.
3. Chủ tên miền thêm Domain property `cdshot.id.vn` trong Google Search Console. Sao chép bản ghi TXT Google cấp vào DNS rồi xác minh. Không chia sẻ mật khẩu DNS hoặc Google.
4. Gửi `https://cdshot.id.vn/sitemap.xml` trong mục Sitemaps. Dùng URL Inspection cho trang chủ, kiểm tra bản trực tiếp và yêu cầu lập chỉ mục nếu hợp lệ. Gửi sitemap không bảo đảm được lập chỉ mục hoặc thứ hạng.
5. Kiểm tra album chia sẻ và trang tài khoản tiếp tục được bảo vệ theo cấu hình hiện có. Chỉ đưa nội dung giới thiệu công khai vào kế hoạch SEO; không đưa ảnh khách hoặc liên kết album riêng vào bài viết và sitemap.

Ngày 27/10/2026: đã triển khai production, đổi origin DNS về VPS, thêm TXT Google và xác nhận công khai, kiểm tra HTTPS/canonical/sitemap mới, bật và kiểm tra chuyển hướng 301 từ miền cũ. Còn bước bấm Xác minh và gửi sitemap trong tài khoản Search Console của chủ website; chưa gắn nền tảng phân tích hoặc đo Core Web Vitals. Chi tiết tại DOMAIN_MIGRATION.md.

## Nội dung nên bổ sung sau khi có ảnh minh họa và quy trình đã xác nhận

- Hướng dẫn studio tạo album sự kiện và chia sẻ ảnh bằng QR, dùng album minh họa do chủ website cho phép công khai.
- Hướng dẫn nhập ảnh từ Google Drive, giải thích yêu cầu thư mục công khai và quyền truy cập qua CDShot.
- Hướng dẫn chọn gói theo số album, dung lượng và nhu cầu tìm khuôn mặt; lấy thông tin từ bảng gói hiện hành để tránh giá/hạn mức lỗi thời.
- Tình huống sử dụng thực tế của studio, chỉ công bố số liệu và nhận xét có bằng chứng và được phép sử dụng.

Mỗi bài có URL riêng, title và description riêng; liên kết đến tính năng liên quan, bảng gói và đăng ký. Chọn chủ đề tiếp theo từ truy vấn thực tế trong Search Console, không tạo nhiều trang chỉ đổi một vài từ khóa.

## Đo hiệu quả

Lưu số liệu gốc ngay sau triển khai. Theo dõi hằng tuần trong 4–8 tuần đầu: trang được lập chỉ mục, lượt hiển thị, lượt nhấp, CTR và truy vấn từ Search Console. Vị trí trung bình là số liệu tham khảo, không phải cam kết thứ hạng.

Khi có công cụ phân tích phù hợp, cấu hình các sự kiện xem gói, nhấp đăng ký, đăng ký thành công và đăng ký gói. Phân biệt nhấp nút với đăng ký thành công. Tính tỷ lệ chuyển đổi organic bằng số đăng ký thành công được quy cho organic chia số phiên organic; chưa thể tính chính xác chỉ bằng Search Console.

## Tài liệu tham khảo

- [Hướng dẫn SEO của Google](https://developers.google.com/search/docs/fundamentals/seo-starter-guide)
- [Bắt đầu với Search Console](https://developers.google.com/search/docs/monitor-debug/search-console-start)
- [Tạo và gửi sitemap](https://developers.google.com/search/docs/crawling-indexing/sitemaps/build-sitemap)
- [Tên website và dữ liệu WebSite](https://developers.google.com/search/docs/appearance/site-names)

## Kiểm tra thay đổi

- Ứng dụng và dự án test biên dịch thành công.
- `home-tests.cjs` và `home-motion-tests.cjs` chạy thành công.
- `git diff --check` không báo lỗi khoảng trắng.
- Ngày 27/10/2026: 9 kiểm tra chuyển miền, sitemap/canonical/robots và render trang chủ đều đạt khi chạy ngoài sandbox. VSTest trong sandbox không kết nối được testhost nên lượt chạy trong sandbox đã dừng.
- Đã kiểm tra phản hồi HTTP, title, canonical, sitemap và chuyển hướng trên production; chưa kiểm tra trực quan bố cục hoặc đo hiệu năng.
