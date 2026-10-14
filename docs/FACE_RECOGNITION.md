# Test nhận diện khuôn mặt

Model: YuNet 2023mar + SFace 2021dec FP32, chạy CPU bằng OpenCV DNN trong .NET 8. Đã tải sẵn model vào `EventPhotoFinder/App_Data/face-models`; license MIT (YuNet) và Apache 2.0 (SFace) đặt cạnh model. Manifest SHA-256 trong `docs/face-models/manifest.json`. Không cần API AI hoặc migration database mới.

## Cách thử trên website

1. Build/chạy lại website profile HTTPS trong Visual Studio.
2. Mở album của studio → **Nhận diện & tìm ảnh**.
3. Album cũ: bấm **Quét khuôn mặt**, chờ tiến trình quét trong chi tiết album hoàn tất. Ảnh mới nhập tự xếp tác vụ nhận diện nếu gói còn hiệu lực và bật tìm khuôn mặt.
4. Chọn ảnh JPEG/PNG có một hoặc nhiều người rõ mặt; tối đa 200 MB / 40 triệu pixel. Xác nhận quyền dùng ảnh, bấm **Tìm ảnh của người này**.
5. Ngưỡng mặc định 0.45. Đổi xuống 0.40/0.36 khi bỏ sót, hoặc lên 0.50/0.60 khi nhiều ảnh nhầm. Điểm cosine không phải xác suất; cần đánh giá với nhiều selfie khác và cả người không có trong album trước khi dùng cho khách.

Tìm ảnh có trên trang thợ ảnh và trang album chia sẻ cho khách. Ảnh truy vấn nhiều người được so khớp theo từng mặt; kết quả là các ảnh có ít nhất một mặt đạt ngưỡng. Không giới hạn tổng số ảnh khớp; mỗi ảnh chỉ xuất hiện một lần, xếp theo điểm tốt nhất giảm dần rồi ID để thứ tự ổn định. Cả trang thợ ảnh và trang chia sẻ phân trang 48 ảnh/lần; chuyển trang dùng kết quả đã lưu tại server, không gửi lại selfie hay chạy nhận diện lại. Vector và selfie không trả về client. Selfie không lưu vào database hay thư mục ảnh; trình duyệt tạo bản ảnh truy vấn tối đa 4096px trước khi gửi. Server vẫn nhận nguồn đến 200 MB khi không tối ưu phía trình duyệt; ASP.NET có thể dùng tệp đệm tạm và tự dọn sau request. Selfie không được lưu lâu dài.

## Pipeline

Quét ảnh gốc đã cache hoặc tải Drive khi thiếu; kiểm tra JPEG/PNG thật và tối đa 40 triệu pixel. Phát hiện toàn ảnh cạnh tối đa 1280px, với ảnh lớn hơn 2000px quét thêm ô 2048px, bước 1600px (có chồng lấn), mỗi ô đầu vào tối đa 1024px. Quy đổi tọa độ về ảnh gốc, gộp hộp trùng IoU >0.35. Căn chỉnh 5 mốc trên ảnh gốc về 112×112, RGB, scale 1, mean 0; suy luận SFace vector 128 chiều. Lưu model/version/pipeline cùng vector và chỉ tìm trong dữ liệu cùng phiên bản còn hiệu lực.

Quét nền có claim/lease 10 phút, giữ số lần thử, tiến trình từng ảnh, kiểm tra source version/path và trạng thái album trước ghi vector. Ảnh nguồn thay đổi vô hiệu hóa vector cũ. Lỗi từng ảnh được hiển thị để retry. Quét lại toàn album thay dữ liệu vector cũ. Album hết hạn/đang xóa không được tìm ảnh. Worker CPU dùng một phiên model tuần tự để tránh lỗi thread safety và tăng tải bộ nhớ.

## Kiểm chứng native

`tools/FaceProbe` chạy thật trên một ảnh gốc ở máy và kiểm tra crop của cùng mặt có khớp vector:

```powershell
dotnet run --project tools/FaceProbe/FaceProbe.csproj -r win-x64 --self-contained false -- 'C:\Users\admin\source\repos\EventPhotoFinder\EventPhotoFinder' 'PATH_TO_ORIGINAL_IMAGE'
```

Probe không ghi vector vào database, không xuất tên người hay lưu crop. Kết quả trên một ảnh album trong phiên triển khai: 27 khuôn mặt, khoảng 3.19 giây trên máy hiện tại; cosine với crop cùng mặt 0.874. Đây là kiểm tra hoạt động, chưa chứng minh độ chính xác với selfie khác góc hoặc toàn album.

Để đối chiếu crop từ ảnh gốc với **vector đã lưu** của một album trên SQL/R2, dùng `ROOT --album ID` thay cho `ROOT IMAGE_PATH`. Công cụ đọc cấu hình/User Secrets, kiểm tra tối đa 8 mặt lớn mỗi ảnh trong 3 ảnh đầu tiên; không sửa database và không lưu crop. Sau khi sửa xử lý ảnh cắt sát viền, kiểm tra album 3 có 22/23 crop khớp ở ngưỡng 0.45; một crop không phát hiện được mặt. Đây chỉ là kiểm tra mẫu trên máy, không phải tỷ lệ chính xác chung.

Ảnh truy vấn được quét cả toàn ảnh và các ô nhỏ khi lớn hơn 2000px. Không còn từ chối ảnh khi phát hiện nhiều mặt. Ảnh truy vấn không phát hiện được mặt ở lượt đầu sẽ thử thêm viền trung tính, với nguồn tối đa 2048px để giới hạn bộ nhớ. Model và ngưỡng so sánh giữ nguyên, không cần quét lại dữ liệu cũ cho thay đổi này. Trang kết quả hiển thị số vector hợp lệ đã so sánh và điểm gần nhất; khi không có vector tương thích, trang yêu cầu quét album thay vì gợi ý giảm ngưỡng.

Model nguồn: https://github.com/opencv/opencv_zoo/tree/main/models/face_detection_yunet ; https://github.com/opencv/opencv_zoo/tree/main/models/face_recognition_sface

Khi chuyển máy: sao chép thư mục face-models cùng các license hoặc tải lại từ OpenCV Zoo (model filename đúng như manifest). Publish bao gồm model. Runtime native hiện dành cho Windows x64; Linux cần runtime OpenCV tương ứng. CPU không cần GPU. Cần đủ dung lượng cho model, native runtime và ảnh gốc 200 MB; không xóa ảnh để giải phóng artifact build.

## Lọc và lấy ảnh sau khi quét

Ngay trong Chi tiết album có form **Lọc ảnh bằng selfie**. Chọn selfie một người, ngưỡng (mặc định 0.45), xác nhận quyền dùng ảnh rồi bấm Lọc. Form dùng cùng pipeline SFace đã quét và chỉ so sánh vector đã lưu; không quét lại toàn album. Kết quả có xem lớn, tải riêng bản gốc, chọn ảnh và **Tải ảnh đã chọn (ZIP)**, cùng nút bỏ lọc để về toàn album.

ZIP dùng bản gốc, không encode/resize, giới hạn 25 ảnh / 500 MB mỗi lượt. Chọn tất cả tự giới hạn theo số lượng và tổng kích thước. Server kiểm tra ownership, album còn hiệu lực và mọi ID nằm trong album trước tải; kiểm tra lại hạn album cho từng ảnh. ZIP ghi trực tiếp ra response, không tạo file ZIP 500 MB trên ổ đĩa. Nếu một ảnh không lấy được, ZIP có THONG-BAO.txt; có thể thử tải riêng ảnh đó. Selfie không được lưu lại giữa các lần tìm kiếm.

## Sửa upload selfie lớn

Form selfie trước đây giới hạn request khoảng 12 MB nên ảnh gốc trên 50 MB bị HTTP 400 ở bước đọc multipart/anti-forgery, trước khi action chạy. Hiện request cho phép 202 MB, mỗi phần multipart tối đa 201 MB, file selfie tối đa 200 MB và 40 triệu pixel. Trình duyệt tự resize nguồn lớn thành JPEG 2048px, quality 95 để gửi nhanh; việc này chỉ ảnh hưởng bản truy vấn, không sửa ảnh gốc album/R2. Nếu quá 200 MB hoặc 40 triệu pixel, giao diện báo rõ lỗi. Bảo vệ anti-forgery vẫn bật. Có kiểm thử gửi file 51 MB với token từ form album, xác nhận request tới bước tìm thay vì bị 400.

## Kết quả lọc nhiều ảnh và phân trang (14/10/2026)

Danh sách ID/điểm khớp được lưu tạm tại `PhotoResultStore` trên server; không lưu selfie, embedding, byte ảnh hoặc URL R2. Trang thợ ảnh giữ mã kết quả ngẫu nhiên 256 bit trong liên kết phân trang và kiểm tra studio/album/gói/hạn album trước lấy kết quả. Trang chia sẻ giữ mã tham chiếu trong cookie mã hóa HttpOnly; danh sách ID không nằm trong cookie. Cookie vẫn kiểm tra hash link, mật khẩu và quyền hiện tại; ảnh không thuộc kết quả của album chỉ cho xem ảnh khớp vẫn bị từ chối, kể cả ở trang sau. Thứ tự điểm khớp không thay đổi khi chuyển trang. ZIP vẫn tối đa 25 ảnh/500 MB mỗi lượt, việc chọn ảnh áp dụng trên trang đang xem.

Kết quả hết hạn sau 30 phút không truy cập, tối đa 12 giờ và không quá hạn album. Cache có ngân sách 64 MB theo kích thước ước lượng; khi cần có thể loại phiên kết quả cũ, không cắt bớt số ảnh khớp. Nếu cache không đủ cho một phiên mới, giao diện báo thử lại thay vì trả một phần kết quả. Restart ứng dụng hoặc album thay đổi sẽ yêu cầu lọc lại; quyền mở khóa bằng mật khẩu vẫn giữ khi chỉ kết quả cache hết hạn. Không cần migration database. Triển khai nhiều instance cần sticky sessions; cache hiện nằm trong RAM riêng từng instance, chưa tích hợp distributed cache.

Kiểm thử bổ sung: 125 ảnh khớp trên ba trang của cả hai luồng, thứ tự điểm giảm dần, không chạy lại engine khi chuyển trang; quyền xem/tải ảnh ở trang thứ ba, chặn ảnh không khớp/album khác, vô hiệu hóa khi nguồn album đổi; cookie giữ 10.000 ID tại server vẫn dưới 1.800 ký tự. Engine giả được dùng cho test phân trang/quyền; thuật toán embedding và ngưỡng nhận diện không thay đổi.

## Chụp selfie trực tiếp

Trang lọc của studio và album chia sẻ có nút Chụp selfie: camera trước, xem lại/chụp lại, Dùng ảnh này, sau đó xác nhận quyền sử dụng và bấm lọc. Camera chỉ mở khi bấm nút, chỉ xin video (không micro), yêu cầu HTTPS hoặc localhost. Không hỗ trợ/bị từ chối quyền vẫn chọn JPEG/PNG từ thiết bị được. Camera dừng khi chụp xong, đóng hộp thoại, ẩn trang hoặc rời trang; kết quả camera đến muộn sau khi đóng sẽ bị hủy. Ảnh chụp giữ toàn khung (không crop hoặc lật byte ảnh), cạnh tối đa 1920px JPEG chất lượng 95, chỉ lưu trong bộ nhớ trình duyệt trước gửi qua form hiện có. Không đổi engine, embedding, ngưỡng hoặc ảnh gốc album. Cần kiểm tra thực tế Safari iOS/Chrome Android và quyền camera trên HTTPS; kiểm thử giả lập không xác nhận chất lượng camera hay độ chính xác selfie thực.
