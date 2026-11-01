# Đăng ký gói trực tiếp

## Luồng sử dụng

- Trang chủ và Photographer → Gói dịch vụ → Đăng ký gói: chọn cách áp dụng, xem quyền lợi và gửi yêu cầu.
- Photographer → Đăng ký của tôi: xem yêu cầu, lịch sử, giá chốt, hạn thanh toán, ngày hiệu lực và chat trực tiếp với CSKH.
- Admin → Yêu cầu đăng ký: lọc trạng thái, mở yêu cầu, chốt giá và hướng dẫn thanh toán.
- Giá chốt có hiệu lực 7 ngày. Sau khi đối chiếu giao dịch thực nhận, quản trị viên nhập mã giao dịch, xác nhận đã nhận đủ tiền và cấp gói. Gói miễn phí vẫn cần xác nhận.
- Các bước tạo, chốt giá, cấp gói và hủy đều ghi lịch sử có người thực hiện, đồng thời gửi tin vào cuộc trò chuyện hỗ trợ hiện có. Tin được lưu trong cùng giao dịch với thay đổi nghiệp vụ; socket chỉ phát sau khi commit.

## Quy tắc

- Đây là đăng ký trực tiếp, thanh toán do CSKH xác minh thủ công. Chưa tạo payment link hay nhận webhook PayOS.
- Lưu giá dự kiến và toàn bộ quyền lợi lúc khách gửi yêu cầu. Sửa/ngừng bán gói sau đó không thay quyền lợi yêu cầu đã gửi. Giá gói được cấp là giá cuối cùng CSKH đã chốt.
- Mỗi studio tối đa một yêu cầu đang chờ cho cùng gói và tối đa 5 yêu cầu đang chờ tổng cộng. Gửi lặp sẽ mở lại yêu cầu hiện có.
- Mã giao dịch chuẩn hóa chữ hoa, không dùng cho hai yêu cầu. Xác nhận lặp không cấp thêm gói. Quản trị viên không sửa giá sau khi đã chốt; cần hủy/tạo yêu cầu mới.
- Nối tiếp: bắt đầu sau ngày hết hạn xa nhất của các gói đã cấp còn thời hạn, hoặc ngay nếu chưa có gói. Áp dụng cả gia hạn và đổi gói cho kỳ sau.
- Nâng cấp ngay (mặc định trên form): xem gói hiện tại, quyền lợi mới và hạn mới dự kiến. CSKH chốt **tổng phí nâng cấp phải trả**, khách mở chi tiết yêu cầu xác nhận phí và thời hạn mới trước khi thanh toán. Không tự quy đổi thời gian còn lại; CSKH chốt số tiền theo thỏa thuận. Gói mới có đủ số ngày hiệu lực kể từ lúc quản trị viên kích hoạt, ngày hết hạn chính thức được ghi khi cấp gói.
- Nâng cấp kết thúc gói hiện tại và cấp gói mới trong cùng giao dịch, không cộng quyền lợi hai gói và không đặt lại mức sử dụng tháng. Quản trị viên không thể cấp nâng cấp khi khách chưa xác nhận. Báo giá ghi nhận ID gói đang thay thế; nếu gói hiện tại đã thay đổi hoặc có gói cấp cho kỳ sau thì từ chối, cần CSKH xử lý và tạo yêu cầu mới.
- Hết hạn thanh toán được hiển thị/từ chối ngay theo thời gian máy chủ; có thể đóng yêu cầu hoặc tạo lại. Tạo lại tự chuyển yêu cầu hết hạn cũ sang trạng thái hết hạn và lưu lịch sử.
- Hủy yêu cầu không hoàn tiền. Nếu đã chuyển tiền, khách phải liên hệ CSKH đối chiếu. Chức năng hoàn tiền tự động không thuộc luồng này.
- Photographer chỉ xem/hủy yêu cầu studio mình. Giá và quyền lợi không lấy từ POST của khách. CSRF, kiểm tra phiên, phiên bản yêu cầu, khóa studio và giao dịch cơ sở dữ liệu bảo vệ các thao tác thay đổi.

## Cơ sở dữ liệu

Migration: `20261017071913_ThemYeuCauDangKyGoi`, thêm hai bảng `YeuCauDangKyGoi`, `LichSuYeuCauGoi` và các chỉ mục chống trùng, không sửa đăng ký cũ.

Script triển khai SQL Server: `deploy/sql/plan-registration.sql`, dành cho database đã có migration `20261016030533_ChonThuMucConDrive`. Chạy script trước khi triển khai bản ứng dụng mới; script kiểm tra lịch sử migration để có thể chạy lại.

Hoặc dùng EF Core `dotnet ef database update --project EventPhotoFinder/EventPhotoFinder.csproj` với cấu hình kết nối đúng database cần triển khai.

## Cập nhật nâng cấp ngay

Migration `20261101080538_XacNhanNangCapNgay` bổ sung thời điểm khách xác nhận và ID gói được thay thế. Chạy `deploy/sql/immediate-upgrade.sql` sau migration `20261017081141_TrangThaiDocThongBao`, trước khi triển khai ứng dụng mới. Script có thể chạy lại, không tự kết nối database khi tạo script.

Yêu cầu đổi ngay đã chốt trước khi cập nhật cần được CSKH rà soát: nếu không còn khớp gói hiện tại thì hủy và tạo yêu cầu mới. Các yêu cầu nối tiếp và các gói đã kích hoạt được giữ nguyên.
