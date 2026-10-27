# Chuyển dope.id.vn sang cdshot.id.vn trên VPS hiện tại

## Trạng thái đã xác nhận ngày 27/10/2026

- Đã lưu A @ với origin `103.77.209.38` trên iNET, giữ bảo vệ OneShield và các bản ghi email.
- Đã thêm TXT Google do chủ website cung cấp và kiểm tra thấy mã xuất hiện công khai qua resolver 8.8.8.8.
- Đã triển khai bản tên miền/SEO lên VPS; bản sao lưu ứng dụng: `C:\EventPhotoFinder\backups\site-cab4233387d64c8eb8c4a230e90e5230`.
- Đã cập nhật cấu hình production, thêm HTTP bindings và bật RedirectFromHosts sau khi kiểm tra tên miền mới hoạt động. Cấu hình trước chuyển miền và trước bật redirect được sao lưu riêng trong thư mục config.
- HTTPS trang chủ và `/Home/Support` của cdshot.id.vn trả 200; tiêu đề CDShot và canonical đúng tên miền mới; sitemap chứa ba URL công khai trên cdshot.id.vn.
- `https://dope.id.vn/Home/Support?migration-check=20261027` trả 301 tới đúng đường dẫn/query tương ứng trên cdshot.id.vn.
- 9 kiểm tra chuyển miền/SEO đạt; các kiểm tra JavaScript trang chủ và hiệu ứng đạt.
- Còn thực hiện trong tài khoản Google của chủ website: bấm Xác minh và gửi sitemap Search Console. Chưa xác nhận DNS/chứng chỉ cho biến thể www.

Tên miền chính mới: `https://cdshot.id.vn`. VPS giữ nguyên: `103.77.209.38` (người dùng đã xác nhận). Không cần tạo lại database, tài khoản, album hoặc storage.

Kiểm tra ngày 27/10/2026: DNS công khai trả `103.56.163.10`, `103.216.118.10`, `103.166.183.10`, là các IP proxy OneShield. NS là `catba.vclouddns.com` và `haiphong.vclouddns.com`; TXT chưa có mã xác minh Google. Trong iNET, A @ trước đó có origin `202.92.6.37`. Đã lưu đổi origin sang `103.77.209.38` và kiểm tra lại danh sách bản ghi; bảo vệ OneShield vẫn bật, các bản ghi email giữ nguyên. Khi proxy bật, DNS công khai có thể tiếp tục trả IP proxy thay vì IP VPS.

## 1. DNS tên miền mới

Thêm tại nhà cung cấp DNS đang được Nameserver của cdshot.id.vn sử dụng:

| Loại | Tên | Giá trị | TTL |
| --- | --- | --- | --- |
| A | @ | 103.77.209.38 | Mặc định |
| CNAME | www | cdshot.id.vn | Mặc định |
| TXT | @ | Mã google-site-verification do Search Console cấp riêng cho cdshot.id.vn | Mặc định |

Chỉnh bản ghi A/CNAME hiện có cùng tên thay vì thêm bản ghi trùng hoặc xung đột. Nếu có AAAA tại @/www, kiểm tra nó trỏ đến IPv6 thật của VPS; không giữ IPv6 của dịch vụ parking. Giữ nguyên MX/SPF/TXT email. Mã xác minh của dope.id.vn không mặc nhiên áp dụng cho cdshot.id.vn.

## 2. IIS và HTTPS

Tại IIS site hiện tại (thư mục `C:\EventPhotoFinder\site`), thêm HTTP binding cho `cdshot.id.vn` và `www.cdshot.id.vn`. Cấp chứng chỉ hợp lệ cho hai tên miền bằng công cụ quản lý chứng chỉ đang dùng trên VPS; thêm HTTPS bindings có SNI. Cổng 80/443 phải phục vụ được từ Internet. Giữ bindings và HTTPS của dope.id.vn để phục vụ liên kết cũ.

Kiểm tra website mới mở được qua HTTPS và chứng chỉ đúng tên miền trước khi chuyển hướng. Nếu DNS do Cloudflare proxy, bảo đảm TLS tới VPS cũng hợp lệ và cấu hình HTTPS ở hai đầu nhất quán.

## 3. Cấu hình production thực tế

Sao lưu `C:\EventPhotoFinder\config\production.json` trước khi sửa. Đây là tệp nằm ngoài mã nguồn; sửa `appsettings.json` hoặc publish mới không ghi đè các giá trị trong tệp này.

Gộp các trường sau vào cấu hình hiện tại, giữ nguyên các bí mật và cấu hình còn lại:

```json
{
  "AllowedHosts": "cdshot.id.vn;www.cdshot.id.vn;dope.id.vn;www.dope.id.vn",
  "Photographer": {
    "PublicBaseUrl": "https://cdshot.id.vn",
    "RedirectFromHosts": []
  },
  "ChatEmail": {
    "PublicBaseUrl": "https://cdshot.id.vn"
  }
}
```

Triển khai ứng dụng và recycle app pool để đọc lại cấu hình. Kiểm tra trang chủ, đăng nhập, bảng gói, tạo liên kết/QR album, sitemap và robots.txt trên tên miền mới. Metadata và sitemap chỉ dùng PublicBaseUrl đã cấu hình. ChatEmail có cấu hình riêng nên cũng phải đổi.

## 4. Bật chuyển hướng sau khi tên miền mới đã hoạt động

Trong `Photographer`, đổi thành:

```json
"RedirectFromHosts": ["dope.id.vn", "www.dope.id.vn", "www.cdshot.id.vn"]
```

Recycle app pool. Middleware chỉ bật ngoài Development, chỉ chuyển GET/HEAD, trả 301 và giữ nguyên đường dẫn cùng query string. Ví dụ `https://dope.id.vn/a/event-2026` chuyển tới `https://cdshot.id.vn/a/event-2026`. Không chuyển mọi URL về trang chủ. POST không chuyển để tránh tự gửi lại biểu mẫu chứa dữ liệu/antiforgery token sang hostname khác.

Cookie đăng nhập, mật khẩu album và kết quả tìm ảnh đang lưu trong cookie không chuyển giữa hai tên miền: người dùng có thể cần đăng nhập, mở khóa hoặc tìm ảnh lại trên tên miền mới. Trang cũ đã mở trước khi chuyển nên được tải lại trước khi gửi biểu mẫu. Liên kết album cũ có thể mở trực tiếp để được chuyển hướng; ô dán liên kết trên tên miền mới hiện chỉ chấp nhận liên kết cùng origin hoặc mã album.

Xác nhận các điều kiện:

- `https://cdshot.id.vn/` trả 200 và canonical đúng tên miền mới.
- `/sitemap.xml` và `/robots.txt` trả 200 và dùng cdshot.id.vn.
- URL cũ trả 301 một bước tới URL tương ứng trên cdshot.id.vn; miền mới không lặp chuyển hướng.
- URL album/ảnh riêng tiếp tục giữ quyền truy cập hiện có và không xuất hiện trong sitemap.
- URL không tồn tại vẫn trả 404 sau chuyển hướng.

Nếu có lỗi, đặt RedirectFromHosts về `[]` rồi recycle trước khi chẩn đoán; không xóa bindings/tên miền cũ. Nếu phải quay hẳn về tên miền cũ, khôi phục cả PublicBaseUrl và ChatEmail:PublicBaseUrl từ bản sao lưu. Chuyển hướng 301 có thể được trình duyệt lưu cache.

## 5. Google Search Console và SEO

Thêm Domain property `cdshot.id.vn`, xác minh TXT tại DNS đang có hiệu lực, rồi gửi `https://cdshot.id.vn/sitemap.xml`. Dùng URL Inspection để kiểm tra trang chủ và yêu cầu lập chỉ mục khi trang hợp lệ. Theo dõi lỗi lập chỉ mục, lượt hiển thị/nhấp và truy vấn hướng tới studio/thợ ảnh.

Nếu dope.id.vn đã được xác minh và đã có dữ liệu/lập chỉ mục, giữ quyền sở hữu cả hai property và dùng công cụ Change of Address sau khi redirects hoạt động. Google khuyến nghị duy trì chuyển hướng ít nhất một năm; cần giữ tên miền cũ và chứng chỉ trong thời gian này. Nếu website cũ chưa được lập chỉ mục, vẫn giữ redirects để các liên kết đã chia sẻ sử dụng được.

Xem [SEO_STUDIO.md](SEO_STUDIO.md) để triển khai nội dung và đo đăng ký gói. Chưa có dữ liệu nghiên cứu lượng tìm kiếm hoặc cam kết thứ hạng. Đợt chuyển miền giữ cấu trúc trang hiện có để dễ theo dõi vấn đề.

Nguồn: [Google: chuyển website khi đổi URL](https://developers.google.com/search/docs/crawling-indexing/site-move-with-url-changes).
