# Đưa EventPhotoFinder lên VPS Windows Server 2022

Gói `artifacts/EventPhotoFinder-vps-win-x64.zip` là bản Release framework-dependent win-x64, gồm model YuNet/SFace, DLL native Windows, web.config và giao diện. Không chứa database, ảnh gốc, User Secrets hay khóa R2 thật.

## 1. Kết nối VPS

Trên laptop nhấn Win+R, nhập `mstsc`, nhập IP VPS và đăng nhập bằng tài khoản nhà cung cấp. Không cần gửi mật khẩu VPS vào chat. Các bước cài đặt dưới đây thực hiện trên VPS.

## 2. Cài IIS và phần mềm

Server Manager → Add Roles and Features → Web Server (IIS). Trong Role Services bật Static Content, Default Document, HTTP Errors, Request Filtering, IIS Management Console và Application Initialization.

Sau khi có IIS, cài **.NET 8 Hosting Bundle x64** từ https://dotnet.microsoft.com/en-us/download/dotnet/8.0 (mục ASP.NET Core Runtime → Hosting Bundle). Nếu cài Hosting Bundle trước IIS, chạy Repair. Khởi động lại VPS sau khi cài.

Cài **Microsoft Visual C++ Redistributable 2015–2022 x64** cho OpenCV native và **SQL Server 2022 Express** cùng SSMS. Database trên laptop đang là SQL Server 2022 Express (16.0.1200.5), vì vậy VPS phải dùng SQL Server 2022 đã cập nhật hoặc phiên bản mới hơn. Chọn instance SQLEXPRESS trong hướng dẫn này.

## 3. Chuyển database đang dùng

Trên laptop mở SSMS, kết nối instance SUGAR → Databases → EventPhotoFinderDb → Tasks → Back Up → Full → chọn file `.bak` tại thư mục SQL Server có quyền ghi. Sao chép `.bak` sang VPS. Trên SSMS của VPS: Databases → Restore Database → Device → chọn `.bak`; mục Files đổi đường dẫn MDF/LDF sang ổ/thư mục của VPS. Không chọn ghi đè database khác.

Cách này giữ tài khoản, studio, album, vector khuôn mặt và đường dẫn object R2. Không chỉ tạo database rỗng, vì ứng dụng Production không tự tạo schema hay admin. Không cần chuyển toàn bộ ảnh nếu đã có trên R2; đối với ảnh/logo chỉ còn ở máy, sao chép các thư mục tương đối `albums`/`logos` vào thư mục data ở VPS, giữ nguyên cấu trúc. Không sao chép các model vào data, model đã có trong gói website.

## 4. Giải nén bản publish

Tạo cấu trúc:

```
C:\EventPhotoFinder\site      # Nội dung ZIP, gồm web.config và EventPhotoFinder.dll
C:\EventPhotoFinder\config    # production.json thật chỉ ở VPS
C:\EventPhotoFinder\data      # cache/ảnh riêng và khóa Data Protection
```

Sao chép ZIP qua Remote Desktop rồi giải nén vào `site`. File DLL phải nằm trực tiếp trong `site`, không thêm một thư mục publish lồng bên trong.

Sao chép `deploy/production.example.json` thành `C:\EventPhotoFinder\config\production.json` trên VPS. Điền:

- ConnectionStrings: `Server=.\SQLEXPRESS;Database=EventPhotoFinderDb;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;`
- AllowedHosts: chỉ IP của VPS, ví dụ `203.0.113.10` khi test không có domain. Không thêm giao thức/port.
- Photographer:PublicBaseUrl: `https://IP_VPS`; sau này đổi sang tên miền HTTPS.
- GoogleDrive:ApiKey và R2:AccountId/AccessKeyId/SecretAccessKey: lấy từ User Secrets hiện có của bạn, không lấy từ appsettings.json trống. Trên laptop Visual Studio → chuột phải project → Manage User Secrets, sao chép đúng từng giá trị vào file trên VPS. Giữ bucket `cdshot`, prefix `eventphotofinder` để đọc ảnh cũ.

Không thay toàn bộ file bằng một nhóm JSON nối bên ngoài; file phải là một object JSON hợp lệ. Không đặt production.json hoặc bản backup database trong wwwroot. Web.config đã đọc file config bằng biến EVENTPHOTO_CONFIG_FILE.

## 5. Tạo website trong IIS và cấp quyền

Application Pools → Add Application Pool: tên **EventPhotoFinder**, .NET CLR **No Managed Code**, Managed Pipeline **Integrated**. Advanced Settings: Enable 32-Bit Applications = False, Load User Profile = True, Start Mode = AlwaysRunning, Idle Time-out = 0, Maximum Worker Processes = 1.

Sites → Add Website: tên EventPhotoFinder, app pool vừa tạo, physical path `C:\EventPhotoFinder\site`. Binding http port 80, không Host name khi test qua IP. Advanced Settings của site: Preload Enabled = True. Nếu Default Web Site đang dùng port 80, dừng nó hoặc thay binding để không trùng.

NTFS permissions: `IIS AppPool\EventPhotoFinder` có Read & Execute ở site; Read ở config; Modify ở data. Chỉ Administrators/SYSTEM và app pool được đọc file cấu hình có khóa bí mật; giữ Administrators/SYSTEM quản trị các thư mục. Không cấp Modify cho Everyone hoặc toàn bộ site.

Trong SSMS ở VPS, đăng nhập bằng Windows administrator rồi chạy sau khi khôi phục DB và tạo app pool:

```sql
USE [master];
CREATE LOGIN [IIS APPPOOL\EventPhotoFinder] FROM WINDOWS;
GO
USE [EventPhotoFinderDb];
CREATE USER [IIS APPPOOL\EventPhotoFinder] FOR LOGIN [IIS APPPOOL\EventPhotoFinder];
ALTER ROLE [db_datareader] ADD MEMBER [IIS APPPOOL\EventPhotoFinder];
ALTER ROLE [db_datawriter] ADD MEMBER [IIS APPPOOL\EventPhotoFinder];
GO
```

Nếu login/user đã tồn tại, bỏ dòng CREATE tương ứng. App chỉ cần quyền đọc/ghi dữ liệu, không cần sysadmin. Kết nối SQL cùng VPS không cần mở cổng SQL ra Internet.

## 6. HTTPS tạm khi chưa có domain

IIS Manager → chọn máy chủ → Server Certificates → Create Self-Signed Certificate → đặt tên `EventPhotoFinder-test`, chọn Personal. Vào site → Bindings → Add → https port 443, chọn chứng chỉ đó. Mở port 80/443 ở Windows Firewall và bảng firewall của nhà cung cấp.

Truy cập `https://IP_VPS`. Trình duyệt báo chứng chỉ chưa được tin cậy/sai tên vì chứng chỉ tự ký; chỉ dùng để test trực tiếp với đúng IP VPS của bạn. Không gửi link này cho khách thực tế. Đăng nhập phải dùng HTTPS, vì cookie đăng nhập có Secure=true. `Https:Port=443` trong mẫu cấu hình bảo đảm HTTP chuyển về HTTPS.

Khi có domain: trỏ DNS A về IP VPS, thêm binding host/domain, cấp chứng chỉ hợp lệ cho domain, cập nhật AllowedHosts và PublicBaseUrl rồi recycle app pool. Tài khoản/R2/database không phải tạo lại.

## 7. Kiểm tra trước khi dùng

- Trang chủ, đăng nhập bằng tài khoản đã có trong database, Admin và Photographer.
- Một album có ảnh R2: ảnh thu nhỏ, mở ảnh gốc, tải ảnh gốc.
- Nhập một thư mục Drive nhỏ, chờ quét mặt, tìm bằng selfie.
- Trang Chia sẻ → mở link/QR có origin IP VPS mới, thử bằng cửa sổ ẩn danh.
- Upload JPEG/PNG lớn, xem quyền tải và mật khẩu album; thử thu hồi link.

Mã bảo vệ link trên laptop dùng Data Protection của máy cũ. Nếu trang Chia sẻ không khôi phục được link sau chuyển máy, dùng **Thu hồi & tạo link mới** riêng cho album đó rồi gửi lại link/QR. Key production mới được lưu ngoài site và mã hóa DPAPI trên VPS; cập nhật phiên bản sau này giữ nguyên data/keys và config. Khi chuyển sang VPS khác, DPAPI khóa theo máy: cần phương án di chuyển key riêng hoặc tạo lại link; sao chép file key đơn thuần không đủ.

## 8. Khi có lỗi

- 500.19 / thiếu AspNetCoreModuleV2: cài/Repair Hosting Bundle sau IIS.
- 500.30: kiểm tra production.json hợp lệ, SQL login/instance, quyền thư mục; mở Event Viewer → Windows Logs → Application. Có thể chạy `dotnet EventPhotoFinder.dll` từ site trong PowerShell với EVENTPHOTO_CONFIG_FILE để xem lỗi khởi động.
- Không quét được mặt: kiểm tra App_Data/face-models, OpenCvSharpExtern.dll, libSkiaSharp.dll và Visual C++ x64.
- Không đăng nhập được: dùng HTTPS, không HTTP.
- Safari hỏi tải tệp `DangNhap`/`DangXuat`: phản hồi chuyển trang của tài khoản dùng HTTP 303 sau POST, `text/html; charset=utf-8`, nội dung HTML có liên kết tiếp tục và `no-store`. Đây là bản sửa tương thích cho phản hồi chuyển hướng; chưa chứng minh lỗi kết nối trên thiết bị xuất phát từ ứng dụng. Sau deploy cần thử đăng nhập/đăng xuất trên iPhone thật. Nếu vẫn báo mất kết nối, đối chiếu IIS log và log proxy theo thời điểm thử, status/substatus/Win32 status, giao thức HTTP và các header `Location`, `Content-Type`, `Content-Disposition`; không ghi giá trị cookie hoặc mật khẩu. Website hiện có lớp proxy quảng bá HTTP/3, nên kiểm tra cả phía proxy thay vì chỉ IIS.
- 413 / ảnh lớn bị từ chối: web.config đã cho 202 MiB; kiểm tra giới hạn thêm ở proxy nếu có.
- Link còn localhost: sửa PublicBaseUrl trong production.json và recycle app pool.

Không chạy app laptop và VPS cùng quét/nhập database dùng chung. Đối với SQL/R2 và site của VPS này, lưu backup database và giữ config/data tách khỏi site khi nâng cấp. Gói publish đã build thành công; cần kiểm tra thực tế trên VPS sau khi cài phần mềm và restore database.

## Cài mới hoàn toàn, không dùng dữ liệu cũ

Bỏ qua bước backup/restore. Trên SSMS của VPS kết nối `.\SQLEXPRESS`, mở `deploy/create-new-vps-database.sql`, chọn **Query → SQLCMD Mode** rồi Execute/F5. Script tạo database nếu chưa có, áp dụng các migration, không DROP database/bảng. Cuối cùng có 8 bảng ứng dụng và bảng lịch sử migration.

Dùng bản ZIP mới có lệnh `--create-admin`. Sau khi giải nén site, điền production.json và cấp quyền thư mục, mở PowerShell trên VPS (tài khoản Administrator) rồi chạy:

```powershell
Set-Location 'C:\EventPhotoFinder\site'
$env:ASPNETCORE_ENVIRONMENT='Production'
$env:EVENTPHOTO_CONFIG_FILE='C:\EventPhotoFinder\config\production.json'
dotnet .\EventPhotoFinder.dll --create-admin
```

Nhập email hợp lệ và mật khẩu ít nhất 12 ký tự. Mật khẩu không hiện trên màn hình, chỉ lưu hash vào database, không ghi vào production.json. Lệnh kết thúc sau khi khởi tạo, không chạy web hay worker. Nếu đã có admin, không đổi mật khẩu tài khoản đó. Sau đó đăng nhập bằng admin vừa tạo khi IIS/HTTPS đã sẵn sàng.

Mẫu production.example.json hiện dùng prefix R2 `eventphotofinder-vps-20261010` để cài mới không trùng các ID ảnh/album cũ trong bucket cdshot. Không xóa ảnh cũ trên R2. Nếu chọn khôi phục database cũ thay vì cài mới, dùng lại prefix cũ `eventphotofinder` như hướng dẫn phía trên. Database mới chưa có gói dịch vụ hoặc thợ ảnh; tạo các mục này trong Admin sau khi đăng nhập được.

## Ảnh nhập Drive trên VPS chậm hoặc không hiện

Bản cập nhật hiển thị preview ngay khi nhập được ảnh thu nhỏ (trước bản gốc), tự cập nhật trang khách khi ảnh sẵn sàng, và giảm gọi HEAD R2 lặp lại với cache metadata tối đa 60 giây / 3000 object. Cache không lưu URL ký và không bỏ kiểm tra quyền trước khi cấp URL. Nút tải gốc chỉ hoạt động khi bản gốc nhập xong. Lỗi IP/referrer/API key, quyền ghi data, thiếu native runtime và quyền ghi R2 được hiển thị rõ trong tiến trình.

Để cập nhật: dừng app pool EventPhotoFinder trong IIS, giải nén ZIP mới và chép đè nội dung vào `C:\EventPhotoFinder\site`, rồi Start app pool. Giữ nguyên `C:\EventPhotoFinder\config` và `data`; không chạy lại script tạo database hoặc tạo lại tài khoản. Không lấy User Secrets trên laptop thay cho production.json ở VPS.

Nếu vẫn không có ảnh, chép `deploy/Test-Vps-Drive.ps1` sang VPS và chạy PowerShell:

```powershell
powershell -ExecutionPolicy Bypass -File .\Test-Vps-Drive.ps1 -FolderUrl 'LINK_THU_MUC_DRIVE'
```

Script chỉ đọc cấu hình và gọi API để kiểm tra thư mục; không sửa cấu hình/database, không tải ảnh gốc, không in khóa. Gửi kết quả status/reason để xác định lỗi. IP được phép là IP public gọi ra từ VPS (thường là 103.77.209.38, nhưng có thể khác khi nhà cung cấp dùng NAT). API key dành cho server nên giới hạn theo IP gọi ra, không HTTP referrer của domain. Không thể khẳng định ngang tốc độ laptop nếu VPS ít RAM/CPU hoặc mạng Drive/R2 chậm; cần đo trên VPS.
