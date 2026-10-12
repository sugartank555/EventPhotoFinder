# Trang khách truy cập album chia sẻ

Link và QR hiện có `/a/{token}` mở trang khách không cần tài khoản. Không cần thay cấu trúc database. `Photographer:VisitorEnabled` đã bật trong Development và mặc định của ứng dụng. Đặt `Photographer:PublicBaseUrl` thành origin HTTPS thực tế khi triển khai; khi thử tại máy dùng `https://localhost:7267`.

- Trong Photographer → Album → Chia sẻ, sao chép link hoặc quét QR. Có thể thử bằng cửa sổ ẩn danh.
- Album có mật khẩu yêu cầu mở khóa trước khi xem ảnh hoặc tìm khuôn mặt.
- Quyền xem toàn bộ: hiển thị ảnh nhập thành công, phân trang 48 ảnh. Quyền chỉ xem ảnh theo người: chưa hiển thị ảnh cho đến khi selfie khớp.
- Tìm khuôn mặt dùng YuNet/SFace và ngưỡng máy chủ, yêu cầu gói đang hoạt động có tính năng này. Không cho khách điều chỉnh ngưỡng để mở rộng quyền tùy ý. Selfie không lưu lâu dài; có thể dùng bộ đệm multipart tạm trong request.
- Ảnh xem trước dùng ảnh đã tạo; khi mở lightbox dùng bản gốc. Có hai nút chuyển ảnh, phím mũi tên, Esc, nút × và vuốt trên điện thoại.
- Khi cho phép tải: tải gốc riêng hoặc ZIP tối đa 25 ảnh / 500 MB. Tắt quyền tải sẽ ẩn các nút và từ chối endpoint tải. Trình duyệt vẫn nhận dữ liệu ảnh để hiển thị.
- Mở khóa và danh sách ảnh khớp được lưu trong cookie mã hóa HttpOnly, SameSite Lax, Secure trên HTTPS, phạm vi riêng theo link, tối đa 12 giờ và không quá hạn album. Cookie gắn với hash link, mật khẩu và các quyền hiện tại. Đổi mật khẩu/quyền hoặc thu hồi link làm quyền cũ mất hiệu lực.
- Mọi endpoint ảnh và ZIP đều kiểm tra token, hạn album, chủ studio đang hoạt động, mật khẩu, quyền xem từng ảnh và quyền tải. URL ký R2 sống ngắn có thể tiếp tục hợp lệ đến lúc hết TTL nếu đã cấp trước khi thu hồi.
- Form POST bảo vệ anti-forgery. Mở khóa/tìm mặt giới hạn 10 lượt mỗi phút theo IP, trả HTTP 429 khi vượt. Trang/ảnh có no-store, no-referrer và noindex.

Kiểm thử tích hợp: khách ẩn danh, mật khẩu sai/đúng/đổi mật khẩu, link bị thu hồi, hết hạn, ảnh album khác, cookie giả, chỉ xem kết quả khớp, quyền tải/ZIP, CSRF và giới hạn thử mật khẩu. Test nhận diện dùng engine giả để kiểm tra quyền; không thay thế đánh giá độ chính xác model với ảnh thật.

Album mới mặc định bật xem toàn bộ ảnh. Link gốc mở thư viện đầy đủ; kết quả lọc được mở với `?filtered=true`. Phân trang giữ chế độ lọc, nút Xem tất cả ảnh trả về thư viện đầy đủ. Album cũ vẫn giữ quyền đã lưu trong database cho đến khi chủ studio bật Xem toàn bộ ảnh trong phần chỉnh sửa album.
