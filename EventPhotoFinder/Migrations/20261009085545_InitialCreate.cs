using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EventPhotoFinder.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "GoiDichVu",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenGoi = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    MoTa = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    SoAlbumToiDaMoiThang = table.Column<int>(type: "int", nullable: false),
                    SoAnhToiDaMoiAlbum = table.Column<int>(type: "int", nullable: false),
                    SoNgayLuuToiDa = table.Column<int>(type: "int", nullable: false),
                    ChoPhepTimKhuonMat = table.Column<bool>(type: "bit", nullable: false),
                    DangHoatDong = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GoiDichVu", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "NguoiDung",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    HoTen = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    MatKhauMaHoa = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    VaiTro = table.Column<int>(type: "int", nullable: false),
                    DangHoatDong = table.Column<bool>(type: "bit", nullable: false),
                    NgayTao = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LanDangNhapCuoi = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PhienBanXacThuc = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NguoiDung", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Studio",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenStudio = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    ThongTinLienHe = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    DuongDanLogo = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    NguoiDungId = table.Column<int>(type: "int", nullable: false),
                    NgayTao = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Studio", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Studio_NguoiDung_NguoiDungId",
                        column: x => x.NguoiDungId,
                        principalTable: "NguoiDung",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DangKyGoi",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StudioId = table.Column<int>(type: "int", nullable: false),
                    GoiDichVuId = table.Column<int>(type: "int", nullable: false),
                    NgayBatDau = table.Column<DateTime>(type: "datetime2", nullable: false),
                    NgayHetHan = table.Column<DateTime>(type: "datetime2", nullable: false),
                    TrangThai = table.Column<int>(type: "int", nullable: false),
                    NgayTao = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DangKyGoi", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DangKyGoi_GoiDichVu_GoiDichVuId",
                        column: x => x.GoiDichVuId,
                        principalTable: "GoiDichVu",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DangKyGoi_Studio_StudioId",
                        column: x => x.StudioId,
                        principalTable: "Studio",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Album",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StudioId = table.Column<int>(type: "int", nullable: false),
                    TenAlbum = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    MoTa = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    NgayDienRa = table.Column<DateTime>(type: "datetime2", nullable: false),
                    MaThuMucDrive = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    LinkThuMucDrive = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    KhoaTaiNguyenDrive = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    AnhBiaId = table.Column<int>(type: "int", nullable: true),
                    MaChiaSeMaHoa = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    MatKhauAlbumMaHoa = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ChoPhepTaiAnh = table.Column<bool>(type: "bit", nullable: false),
                    ChoPhepXemTatCaAnh = table.Column<bool>(type: "bit", nullable: false),
                    NgayHetHan = table.Column<DateTime>(type: "datetime2", nullable: false),
                    TrangThai = table.Column<int>(type: "int", nullable: false),
                    NgayTao = table.Column<DateTime>(type: "datetime2", nullable: false),
                    NgayCapNhat = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Album", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Album_Studio_StudioId",
                        column: x => x.StudioId,
                        principalTable: "Studio",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "HinhAnh",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AlbumId = table.Column<int>(type: "int", nullable: false),
                    MaTepDrive = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    KhoaTaiNguyenDrive = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    TenTepGoc = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    LoaiTep = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    KichThuocTep = table.Column<long>(type: "bigint", nullable: false),
                    NgaySuaNguon = table.Column<DateTime>(type: "datetime2", nullable: true),
                    MaKiemTraNguon = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    PhienBanNguon = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    DuongDanAnhNho = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    DuongDanAnhXemTruoc = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ChieuRong = table.Column<int>(type: "int", nullable: false),
                    ChieuCao = table.Column<int>(type: "int", nullable: false),
                    SoKhuonMat = table.Column<int>(type: "int", nullable: false),
                    TrangThaiNhapAnh = table.Column<int>(type: "int", nullable: false),
                    TrangThaiNhanDien = table.Column<int>(type: "int", nullable: false),
                    MaLoi = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    NoiDungLoi = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    NgayTao = table.Column<DateTime>(type: "datetime2", nullable: false),
                    NgayXuLy = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HinhAnh", x => x.Id);
                    table.ForeignKey(
                        name: "FK_HinhAnh_Album_AlbumId",
                        column: x => x.AlbumId,
                        principalTable: "Album",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CongViecNen",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AlbumId = table.Column<int>(type: "int", nullable: false),
                    HinhAnhId = table.Column<int>(type: "int", nullable: true),
                    LoaiCongViec = table.Column<int>(type: "int", nullable: false),
                    TrangThai = table.Column<int>(type: "int", nullable: false),
                    SoLanThu = table.Column<int>(type: "int", nullable: false),
                    SoLanThuToiDa = table.Column<int>(type: "int", nullable: false),
                    TienDo = table.Column<int>(type: "int", nullable: false),
                    LanThuTiepTheo = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ThoiDiemHetHanKhoa = table.Column<DateTime>(type: "datetime2", nullable: true),
                    MaWorker = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    MaLoi = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    NoiDungLoi = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    NgayTao = table.Column<DateTime>(type: "datetime2", nullable: false),
                    NgayBatDau = table.Column<DateTime>(type: "datetime2", nullable: true),
                    NgayHoanThanh = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CongViecNen", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CongViecNen_Album_AlbumId",
                        column: x => x.AlbumId,
                        principalTable: "Album",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CongViecNen_HinhAnh_HinhAnhId",
                        column: x => x.HinhAnhId,
                        principalTable: "HinhAnh",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "KhuonMatAnh",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    HinhAnhId = table.Column<int>(type: "int", nullable: false),
                    ToaDoX = table.Column<float>(type: "real", nullable: false),
                    ToaDoY = table.Column<float>(type: "real", nullable: false),
                    ChieuRongKhuonMat = table.Column<float>(type: "real", nullable: false),
                    ChieuCaoKhuonMat = table.Column<float>(type: "real", nullable: false),
                    VectorKhuonMat = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    SoChieuVector = table.Column<int>(type: "int", nullable: false),
                    TenModel = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    PhienBanModel = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    PhienBanQuyTrinh = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    DiemChatLuong = table.Column<float>(type: "real", nullable: true),
                    ConHieuLuc = table.Column<bool>(type: "bit", nullable: false),
                    NgayTao = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KhuonMatAnh", x => x.Id);
                    table.ForeignKey(
                        name: "FK_KhuonMatAnh_HinhAnh_HinhAnhId",
                        column: x => x.HinhAnhId,
                        principalTable: "HinhAnh",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Album_AnhBiaId",
                table: "Album",
                column: "AnhBiaId");

            migrationBuilder.CreateIndex(
                name: "IX_Album_MaChiaSeMaHoa",
                table: "Album",
                column: "MaChiaSeMaHoa",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Album_StudioId_NgayTao",
                table: "Album",
                columns: new[] { "StudioId", "NgayTao" });

            migrationBuilder.CreateIndex(
                name: "IX_CongViecNen_AlbumId",
                table: "CongViecNen",
                column: "AlbumId");

            migrationBuilder.CreateIndex(
                name: "IX_CongViecNen_HinhAnhId",
                table: "CongViecNen",
                column: "HinhAnhId");

            migrationBuilder.CreateIndex(
                name: "IX_CongViecNen_TrangThai_LanThuTiepTheo",
                table: "CongViecNen",
                columns: new[] { "TrangThai", "LanThuTiepTheo" });

            migrationBuilder.CreateIndex(
                name: "IX_CongViecNen_TrangThai_ThoiDiemHetHanKhoa",
                table: "CongViecNen",
                columns: new[] { "TrangThai", "ThoiDiemHetHanKhoa" });

            migrationBuilder.CreateIndex(
                name: "IX_DangKyGoi_GoiDichVuId",
                table: "DangKyGoi",
                column: "GoiDichVuId");

            migrationBuilder.CreateIndex(
                name: "IX_DangKyGoi_StudioId",
                table: "DangKyGoi",
                column: "StudioId");

            migrationBuilder.CreateIndex(
                name: "IX_HinhAnh_AlbumId_MaTepDrive",
                table: "HinhAnh",
                columns: new[] { "AlbumId", "MaTepDrive" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_KhuonMatAnh_HinhAnhId",
                table: "KhuonMatAnh",
                column: "HinhAnhId");

            migrationBuilder.CreateIndex(
                name: "IX_NguoiDung_Email",
                table: "NguoiDung",
                column: "Email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Studio_NguoiDungId",
                table: "Studio",
                column: "NguoiDungId",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Album_HinhAnh_AnhBiaId",
                table: "Album",
                column: "AnhBiaId",
                principalTable: "HinhAnh",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Album_HinhAnh_AnhBiaId",
                table: "Album");

            migrationBuilder.DropTable(
                name: "CongViecNen");

            migrationBuilder.DropTable(
                name: "DangKyGoi");

            migrationBuilder.DropTable(
                name: "KhuonMatAnh");

            migrationBuilder.DropTable(
                name: "GoiDichVu");

            migrationBuilder.DropTable(
                name: "HinhAnh");

            migrationBuilder.DropTable(
                name: "Album");

            migrationBuilder.DropTable(
                name: "Studio");

            migrationBuilder.DropTable(
                name: "NguoiDung");
        }
    }
}
