# Gói dịch vụ: giá, thời hạn và hạn mức

## Các thuộc tính mới

| Trường | Ý nghĩa |
|---|---|
| `GiaDichVu` | Giá VND nguyên cho cả thời hạn gói. Null: liên hệ báo giá; 0: miễn phí. Không có thanh toán trực tuyến hoặc tự thu tiền. |
| `SoNgayHieuLuc` | 1–3.650 ngày; mặc định 30 ngày. Khác `SoNgayLuuToiDa` của từng album. |
| `DungLuongToiDaBytes` | Tổng dung lượng các tệp thuộc studio trong kho đang cấu hình. Admin nhập GiB, 1 GiB = 1.073.741.824 byte. |
| `SoAlbumHoatDongToiDa` | Số album chưa hết hạn, chưa xóa hoạt động cùng lúc. |
| `SoAnhQuetKhuonMatMoiThang` | Số lần máy chủ bắt đầu phân tích ảnh album. Quét lại hoặc phân tích lỗi vẫn tính một lượt; lỗi tải nguồn trước phân tích chưa tính. |
| `SoLuotTimKhuonMatMoiThang` | Số lần bắt đầu phân tích selfie, dùng chung cho khách và studio. Không tìm ra mặt/ảnh hoặc phân tích lỗi vẫn tính lượt. Bị chặn do hết hạn mức, thiếu đồng ý, kích thước sai hoặc máy chủ bận trước phân tích không tính. |

Các hạn mức mới null nghĩa là chưa giới hạn; 0 nghĩa là không có lượt/dung lượng tương ứng. Các hạn mức album/tháng, ảnh/album, ngày lưu và quyền tìm khuôn mặt cũ giữ nguyên.

Trang giới thiệu đọc dữ liệu từ database, hiển thị thẻ gói gồm giá/thời hạn và toàn bộ hạn mức. Không tự tạo giá cho các gói hiện tại. Bản ghi cũ chưa nhập giá tiếp tục hiển thị “Liên hệ báo giá”.

## Cấp gói và giữ quyền lợi

Admin → Gói dịch vụ để tạo/sửa bảng gói. Admin → Đăng ký gói → Gán gói cho studio: bỏ trống ngày hết hạn để lấy ngày bắt đầu + `SoNgayHieuLuc`; có thể cấp ngắn hơn, không vượt thời hạn gói. Thời gian nhập ở màn hình này vẫn dùng UTC như trước.

`DangKyGoi.CauHinhGoi` chụp tên, mô tả, giá và quyền lợi lúc cấp. Thay đổi/tắt gói trong danh mục không thay quyền lợi các đăng ký đã chụp; hủy đăng ký để thu hồi. Migration chụp các đăng ký cũ thuộc gói đang hoạt động trước khi cho sửa danh mục; không kích hoạt lại gói cũ đang bị tắt. Đăng ký cũ chưa có snapshot có đường đọc tương thích, nhưng cần chạy migration trước khi dùng code mới.

Hạn mức tháng theo tháng dương lịch Việt Nam (UTC+7), dùng chung theo studio và không reset khi nâng/cấp lại gói. Bộ đếm bắt đầu từ lúc triển khai, không suy đoán lịch sử tìm kiếm trước đó. Tạo album và các bộ đếm được kiểm tra trong transaction và khóa theo studio trên SQL Server.

## Dung lượng và đối soát

`TepLuuTru` ghi một bản ghi theo đường dẫn đối tượng, tính cả original, grid/detail/thumbnail, cache gốc và logo. Bản cache local của cùng đối tượng R2 không bị tính lần thứ hai. Khi R2 tắt và hệ thống chỉ dùng local, tính các tệp local tương ứng; không coi cache local là toàn bộ dữ liệu cloud nếu R2 đang cấu hình nhưng bị tắt.

Trước ghi tệp, hệ thống giữ dung lượng trong database, ngăn các lượt nhập đồng thời vượt tổng hạn mức. Hoàn tất ghi mới chốt dung lượng thực. Xóa tệp/album chỉ giải phóng hạn mức sau khi xóa kho lưu trữ và bản local thành công. Lỗi ghi có thể để lại dung lượng giữ chỗ để không bỏ sót object đã upload nhưng chưa xác nhận; dùng đối soát sau khi tác vụ dừng để sửa số dư. Lease giữ chỗ 6 phút, deadline ghi tối đa 4 phút.

Studio cũ được đánh dấu chưa đối soát trong migration. Trước cấp gói giới hạn lưu trữ, vào Admin → Studio → Chi tiết → **Đối soát dung lượng**. Hành động chỉ đọc kích thước các object thuộc album/logo của studio trong prefix hiện tại, cập nhật sổ dung lượng; không xóa/chuyển ảnh. Không chạy khi còn lease ghi hiệu lực. R2 cần quyền List. Chạy lại an toàn, không cộng dồn số dư.

Nếu đổi bucket/prefix hoặc nhập dữ liệu bằng công cụ ngoài luồng ghi của ứng dụng, cần dừng nhập nền và đối soát lại trước khi áp dụng giới hạn. Không đổi prefix sang thư mục của môi trường khác để lấy chung hạn mức. Những object không gắn với album/studio trong database cần được quản trị viên xác định riêng, không tự nhận quyền sở hữu hoặc xóa.

Trang Gói dịch vụ của studio hiển thị dung lượng, album đang hoạt động, quét/tìm tháng này và hạn mức đã cấp. Khi hết dung lượng, dữ liệu hiện có vẫn đọc được; tạo thêm biến thể có thể phải dùng ảnh xem trước sẵn có. Bản gốc chưa lưu mà cần nhập thêm có thể chưa tải được cho đến khi giải phóng/nâng dung lượng.

## Triển khai

1. Backup SQL theo quy trình vận hành, dừng web/worker trong lúc nâng schema.
2. Database đã có migration `20261014050607_ThongBaoEmailChat`: áp dụng `deploy/sql/service-plan-quotas.sql` bằng tài khoản SQL phù hợp. Script kiểm tra lịch sử migration và chạy trong transaction. Nếu database cũ hơn, áp dụng các migration còn thiếu trước.
3. Publish code mới; không chạy bản mới trên schema cũ.
4. Đối soát studio cũ; nhập giá/hạn mức trong Admin. Chỉ cấp gói mới sau khi kiểm tra nội dung công khai.
5. Nghiệm thu tạo album vượt giới hạn, tìm/quét hết lượt, lưu đủ dung lượng, xóa giải phóng dung lượng và gói đã cấp không đổi khi sửa danh mục.

Migration đã được chuẩn bị trong mã nguồn; không tự áp dụng lên database thật hoặc triển khai VPS trong tác vụ này.
