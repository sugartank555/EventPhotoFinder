
using EventPhotoFinder.Models;
using Microsoft.EntityFrameworkCore;

namespace EventPhotoFinder.Data;

public class UngDungDbContext : DbContext
{
    public UngDungDbContext(
        DbContextOptions<UngDungDbContext> options)
        : base(options)
    {
    }

    public DbSet<NguoiDung> NguoiDungs => Set<NguoiDung>();
    public DbSet<TinNhanChat> TinNhanChats => Set<TinNhanChat>();
    public DbSet<TrangThaiDocChat> TrangThaiDocChats => Set<TrangThaiDocChat>();
    public DbSet<YeuCauGoiDaXem> YeuCauGoiDaXems => Set<YeuCauGoiDaXem>();
    public DbSet<Studio> Studios => Set<Studio>();
    public DbSet<GoiDichVu> GoiDichVus => Set<GoiDichVu>();
    public DbSet<DangKyGoi> DangKyGois => Set<DangKyGoi>();
    public DbSet<YeuCauDangKyGoi> YeuCauDangKyGois => Set<YeuCauDangKyGoi>();
    public DbSet<LichSuYeuCauGoi> LichSuYeuCauGois => Set<LichSuYeuCauGoi>();
    public DbSet<Album> Albums => Set<Album>();
    public DbSet<HinhAnh> HinhAnhs => Set<HinhAnh>();
    public DbSet<KhuonMatAnh> KhuonMatAnhs => Set<KhuonMatAnh>();
    public DbSet<CongViecNen> CongViecNens => Set<CongViecNen>();
    public DbSet<SuDungGoiThang> SuDungGoiThangs => Set<SuDungGoiThang>();
    public DbSet<TepLuuTru> TepLuuTrus => Set<TepLuuTru>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<TrangThaiDocChat>(read =>
        {
            read.ToTable("TrangThaiDocChat").HasKey(x => new { x.NguoiDungId, x.ThoAnhId });
            read.HasOne<NguoiDung>().WithMany().HasForeignKey(x => x.NguoiDungId).OnDelete(DeleteBehavior.Restrict);
            read.HasOne<NguoiDung>().WithMany().HasForeignKey(x => x.ThoAnhId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<YeuCauGoiDaXem>(read =>
        {
            read.ToTable("YeuCauGoiDaXem").HasKey(x => new { x.NguoiDungId, x.YeuCauDangKyGoiId });
            read.HasOne<NguoiDung>().WithMany().HasForeignKey(x => x.NguoiDungId).OnDelete(DeleteBehavior.Restrict);
            read.HasOne<YeuCauDangKyGoi>().WithMany().HasForeignKey(x => x.YeuCauDangKyGoiId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<YeuCauDangKyGoi>(request =>
        {
            request.ToTable("YeuCauDangKyGoi");
            request.Property(x => x.GiaDeXuat).HasPrecision(18, 0);
            request.Property(x => x.GiaChot).HasPrecision(18, 0);
            request.Property(x => x.PhienBan).IsConcurrencyToken();
            request.HasOne(x => x.Studio).WithMany().HasForeignKey(x => x.StudioId).OnDelete(DeleteBehavior.Restrict);
            request.HasOne(x => x.GoiDichVu).WithMany().HasForeignKey(x => x.GoiDichVuId).OnDelete(DeleteBehavior.Restrict);
            request.HasOne(x => x.DangKyGoi).WithMany().HasForeignKey(x => x.DangKyGoiId).OnDelete(DeleteBehavior.Restrict);
            request.HasIndex(x => new { x.StudioId, x.GoiDichVuId }).IsUnique().HasFilter("[TrangThai] IN (0, 1)");
            request.HasIndex(x => new { x.TrangThai, x.NgayTao });
            request.HasIndex(x => x.DangKyGoiId).IsUnique().HasFilter("[DangKyGoiId] IS NOT NULL");
            request.HasIndex(x => x.MaGiaoDich).IsUnique().HasFilter("[MaGiaoDich] IS NOT NULL");
        });
        modelBuilder.Entity<LichSuYeuCauGoi>(history =>
        {
            history.ToTable("LichSuYeuCauGoi");
            history.HasOne(x => x.YeuCauDangKyGoi).WithMany(x => x.LichSu).HasForeignKey(x => x.YeuCauDangKyGoiId).OnDelete(DeleteBehavior.Restrict);
            history.HasOne(x => x.NguoiDung).WithMany().HasForeignKey(x => x.NguoiDungId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<GoiDichVu>().Property(x=>x.GiaDichVu).HasPrecision(18,0);
        modelBuilder.Entity<GoiDichVu>().Property(x=>x.SoNgayHieuLuc).HasDefaultValue(30);
        modelBuilder.Entity<SuDungGoiThang>().ToTable("SuDungGoiThang").HasKey(x=>new{x.StudioId,x.Thang});
        modelBuilder.Entity<SuDungGoiThang>().HasOne<Studio>().WithMany().HasForeignKey(x=>x.StudioId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<TepLuuTru>().ToTable("TepLuuTru").HasKey(x=>x.DuongDan);
        modelBuilder.Entity<TepLuuTru>().HasIndex(x=>x.StudioId);
        modelBuilder.Entity<TepLuuTru>().HasIndex(x=>x.AlbumId);
        modelBuilder.Entity<TepLuuTru>().HasOne<Studio>().WithMany().HasForeignKey(x=>x.StudioId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<TinNhanChat>(chat =>
        {
            chat.ToTable("TinNhanChat");
            chat.HasOne(x => x.ThoAnh).WithMany().HasForeignKey(x => x.ThoAnhId).OnDelete(DeleteBehavior.Restrict);
            chat.HasOne(x => x.NguoiGui).WithMany().HasForeignKey(x => x.NguoiGuiId).OnDelete(DeleteBehavior.Restrict);
            chat.HasIndex(x => new { x.ThoAnhId, x.Id });
            chat.HasIndex(x => new { x.NguoiGuiId, x.MaYeuCau }).IsUnique();
            chat.HasIndex(x => new { x.EmailChoGui, x.EmailThuLaiLuc });
        });

        // Đặt tên bảng trong SQL Server
        modelBuilder.Entity<NguoiDung>().ToTable("NguoiDung");
        modelBuilder.Entity<Studio>().ToTable("Studio");
        modelBuilder.Entity<GoiDichVu>().ToTable("GoiDichVu");
        modelBuilder.Entity<DangKyGoi>().ToTable("DangKyGoi");
        modelBuilder.Entity<Album>().ToTable("Album");
        modelBuilder.Entity<HinhAnh>().ToTable("HinhAnh");
        modelBuilder.Entity<KhuonMatAnh>().ToTable("KhuonMatAnh");
        modelBuilder.Entity<CongViecNen>().ToTable("CongViecNen");

        // Email duy nhất
        modelBuilder.Entity<NguoiDung>()
            .HasIndex(x => x.Email)
            .IsUnique();

        // Một người dùng sở hữu một Studio
        modelBuilder.Entity<Studio>()
            .HasOne(x => x.NguoiDung)
            .WithOne(x => x.Studio)
            .HasForeignKey<Studio>(x => x.NguoiDungId)
            .OnDelete(DeleteBehavior.Restrict);

        // Studio có nhiều Album
        modelBuilder.Entity<Album>()
            .HasOne(x => x.Studio)
            .WithMany(x => x.DanhSachAlbum)
            .HasForeignKey(x => x.StudioId)
            .OnDelete(DeleteBehavior.Restrict);

        // Album có nhiều hình ảnh
        modelBuilder.Entity<HinhAnh>()
            .HasOne(x => x.Album)
            .WithMany(x => x.DanhSachAnh)
            .HasForeignKey(x => x.AlbumId)
            .OnDelete(DeleteBehavior.Cascade);

        // Hình ảnh có nhiều khuôn mặt
        modelBuilder.Entity<KhuonMatAnh>()
            .HasOne(x => x.HinhAnh)
            .WithMany(x => x.DanhSachKhuonMat)
            .HasForeignKey(x => x.HinhAnhId)
            .OnDelete(DeleteBehavior.Cascade);

        // Ảnh bìa Album
        modelBuilder.Entity<Album>()
            .HasOne(x => x.AnhBia)
            .WithMany()
            .HasForeignKey(x => x.AnhBiaId)
            .OnDelete(DeleteBehavior.NoAction);

        // Studio đăng ký nhiều gói theo thời gian
        modelBuilder.Entity<DangKyGoi>()
            .HasOne(x => x.Studio)
            .WithMany(x => x.DanhSachDangKyGoi)
            .HasForeignKey(x => x.StudioId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<DangKyGoi>()
            .HasOne(x => x.GoiDichVu)
            .WithMany(x => x.DanhSachDangKyGoi)
            .HasForeignKey(x => x.GoiDichVuId)
            .OnDelete(DeleteBehavior.Restrict);

        // Công việc nền theo Album
        modelBuilder.Entity<CongViecNen>()
            .HasOne(x => x.Album)
            .WithMany(x => x.DanhSachCongViec)
            .HasForeignKey(x => x.AlbumId)
            .OnDelete(DeleteBehavior.Restrict);

        // Công việc nền có thể theo một ảnh
        modelBuilder.Entity<CongViecNen>()
            .HasOne(x => x.HinhAnh)
            .WithMany()
            .HasForeignKey(x => x.HinhAnhId)
            .OnDelete(DeleteBehavior.NoAction);

        // Không nhập trùng ảnh từ Drive
        modelBuilder.Entity<HinhAnh>()
            .HasIndex(x => new { x.AlbumId, x.MaTepDrive })
            .IsUnique();

        // Mã chia sẻ duy nhất
        modelBuilder.Entity<Album>()
            .HasIndex(x => x.MaChiaSeMaHoa)
            .IsUnique();

        modelBuilder.Entity<Album>()
            .HasIndex(x => x.DuoiLinkChiaSe)
            .IsUnique()
            .HasFilter("[DuoiLinkChiaSe] IS NOT NULL");

        // Index tìm kiếm
        modelBuilder.Entity<Album>()
            .HasIndex(x => new { x.StudioId, x.NgayTao });

        modelBuilder.Entity<KhuonMatAnh>()
            .HasIndex(x => x.HinhAnhId);

        modelBuilder.Entity<CongViecNen>()
            .HasIndex(x => new
            {
                x.TrangThai,
                x.LanThuTiepTheo
            });

        modelBuilder.Entity<CongViecNen>()
            .HasIndex(x => new
            {
                x.TrangThai,
                x.ThoiDiemHetHanKhoa
            });
    }
}
