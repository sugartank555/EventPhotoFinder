using System.ComponentModel.DataAnnotations;
using EventPhotoFinder.Models;
using EventPhotoFinder.Models.Enums;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace EventPhotoFinder.Areas.Photographer.ViewModels;

public class PhanTrangVM
{
    public int Trang { get; set; } = 1;
    public int Tong { get; set; }
    public int KichThuoc { get; set; } = 12;
    public int SoTrang => Math.Max(1, (int)Math.Ceiling(Tong / (double)KichThuoc));
}
public class BangDieuKhienVM
{
    public string TenStudio { get; set; } = "";
    public int TongAlbum { get; set; }
    public int TongAnh { get; set; }
    public int AlbumSanSang { get; set; }
    public int JobLoi { get; set; }
    public int JobChoXuLy { get; set; }
    public int JobDangChay { get; set; }
    public int AlbumThangNay { get; set; }
    public List<Album> Albums { get; set; } = new();
    public int TongAlbumSapHetHan { get; set; }
    public List<Album> AlbumsSapHetHan { get; set; } = new();
    public DangKyGoi? Goi { get; set; }
}
public class StudioVM
{
    [Required(ErrorMessage = "Vui lòng nhập tên studio."), StringLength(150)]
    public string TenStudio { get; set; } = "";
    [StringLength(500, ErrorMessage = "Thông tin liên hệ tối đa 500 ký tự.")]
    public string? ThongTinLienHe { get; set; }
    public IFormFile? Logo { get; set; }
    public bool XoaLogo { get; set; }
    [BindNever] public bool CoLogo { get; set; }
}
public class DoiMatKhauVM
{
    [Required(ErrorMessage = "Nhập mật khẩu hiện tại."), DataType(DataType.Password)]
    public string MatKhauHienTai { get; set; } = "";
    [Required(ErrorMessage = "Nhập mật khẩu mới."), StringLength(128, MinimumLength = 12, ErrorMessage = "Mật khẩu mới cần từ 12 đến 128 ký tự."), DataType(DataType.Password)]
    public string MatKhauMoi { get; set; } = "";
    [Compare(nameof(MatKhauMoi), ErrorMessage = "Mật khẩu xác nhận chưa khớp."), DataType(DataType.Password)]
    public string XacNhanMatKhau { get; set; } = "";
}
public class AlbumVM
{
    [Required(ErrorMessage = "Vui lòng nhập tên album."), StringLength(200)]
    public string TenAlbum { get; set; } = "";
    [StringLength(2000)] public string? MoTa { get; set; }
    [Required, DataType(DataType.Date)] public DateTime NgayDienRa { get; set; } = PhotographerUi.HomNay;
    [Required(ErrorMessage = "Nhập link thư mục Google Drive công khai."), StringLength(2000)]
    public string LinkThuMucDrive { get; set; } = "";
    public bool IncludeDriveRoot { get; set; } = true;
    [MaxLength(50)] public List<string> SelectedDriveFolderIds { get; set; } = new();
    [MaxLength(50)] public List<string> SelectedDriveFolderPaths { get; set; } = new();
    [BindNever] public List<EventPhotoFinder.Services.GoogleDrive.DriveFolder>? VerifiedDriveFolders { get; set; }
    [Required, DataType(DataType.Date)] public DateTime NgayHetHan { get; set; } = PhotographerUi.HomNay.AddDays(6);
    public bool ChoPhepTaiAnh { get; set; } = true;
    public bool ChoPhepXemTatCaAnh { get; set; } = true;
    [StringLength(128, MinimumLength = 6, ErrorMessage = "Mật khẩu album cần từ 6 đến 128 ký tự."), DataType(DataType.Password)]
    public string? MatKhauAlbum { get; set; }
    public bool XoaMatKhau { get; set; }
    [BindNever] public bool CoMatKhau { get; set; }
    [BindNever] public DangKyGoi? Goi { get; set; }
    [BindNever] public int AlbumThangNay { get; set; }
    [BindNever] public DateTime? NgayHetHanToiDa { get; set; }
}
public class AlbumDanhSachVM : PhanTrangVM
{
    public List<Album> Albums { get; set; } = new();
    public string? TimKiem { get; set; }
    public TrangThaiAlbum? TrangThai { get; set; }
    public string? ThoiHan { get; set; }
}
public class AlbumChiTietVM
{
    public Album Album { get; set; } = null!;
    public int TongAnh { get; set; }
    public int AnhHoanThanh { get; set; }
    public int AnhLoi { get; set; }
    public List<HinhAnh> Anh { get; set; } = new();
    public List<CongViecNen> Jobs { get; set; } = new();
    public bool ConHieuLuc => PhotographerUi.ConHieuLuc(Album);
}
public class HinhAnhDanhSachVM : PhanTrangVM
{
    public Album Album { get; set; } = null!;
    public List<HinhAnh> Anh { get; set; } = new();
    public bool ChiLoi { get; set; }
    public string? TimKiem { get; set; }
}
public class CongViecDanhSachVM : PhanTrangVM
{
    public List<CongViecNen> Jobs { get; set; } = new();
    public TrangThaiCongViec? TrangThai { get; set; }
    public int? AlbumId { get; set; }
}
public class ChiaSeVM
{
    public Album Album { get; set; } = null!;
    public string? Link { get; set; }
    public bool VisitorDaCauHinh { get; set; }
    public string? DuoiLink { get; set; }
}
public class GoiDichVuVM
{
    public List<GoiDichVu> CacGoiDangMo { get; set; } = new();
    public int AlbumHoatDong { get; set; }
    public long DungLuongDaDung { get; set; }
    public bool DaDoiSoatDungLuong { get; set; }
    public SuDungGoiThang SuDungThang { get; set; } = new();
    public DangKyGoi? Goi { get; set; }
    public int AlbumThangNay { get; set; }
    public List<DangKyGoi> LichSu { get; set; } = new();
}
public static class PhotographerUi
{
    public static string? PhotoRevision(string? path) => path == null ? null :
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(path)))[..16];
    public static DateTime HomNay => DateTime.UtcNow.AddHours(7).Date;
    public static DateTime DauThangUtc => DateTime.SpecifyKind(new DateTime(HomNay.Year, HomNay.Month, 1).AddHours(-7), DateTimeKind.Utc);
    public static DateTime CuoiNgayUtc(DateTime date) => DateTime.SpecifyKind(date.Date.AddDays(1).AddHours(-7).AddTicks(-1), DateTimeKind.Utc);
    public static bool ConHieuLuc(Album album) => album.NgayHetHan > DateTime.UtcNow && album.TrangThai != TrangThaiAlbum.HetHan && album.TrangThai != TrangThaiAlbum.DangXoa;
    public static string Ten(object value) => value.ToString() switch
    {
        "BanNhap" => "Bản nháp", "DangNhapAnh" => "Đang nhập ảnh", "DangXuLy" => "Đang xử lý", "SanSang" => "Sẵn sàng",
        "SanSangMotPhan" => "Sẵn sàng một phần", "ThatBai" => "Thất bại", "HetHan" => "Hết hạn", "DangXoa" => "Đang xóa",
        "ChoXuLy" => "Chờ xử lý", "HoanThanh" => "Hoàn thành", "BoQua" => "Bỏ qua", "HoatDong" => "Hoạt động",
        "TamKhoa" => "Tạm khóa", "DaHuy" => "Đã hủy", "DangChay" => "Đang chạy", "NhapAnhTuDrive" => "Nhập ảnh từ Drive",
        "XuLyKhuonMat" => "Xử lý khuôn mặt", "DongBoDrive" => "Đồng bộ Drive", "DonDepAlbum" => "Dọn dữ liệu album", _ => value.ToString() ?? ""
    };
    public static string Mau(object value) => value.ToString() switch
    {
        "SanSang" or "HoanThanh" or "HoatDong" => "success", "ThatBai" => "danger",
        "SanSangMotPhan" or "DangXoa" or "TamKhoa" => "warning", "DangXuLy" or "DangChay" or "DangNhapAnh" => "info", _ => "secondary"
    };
}
