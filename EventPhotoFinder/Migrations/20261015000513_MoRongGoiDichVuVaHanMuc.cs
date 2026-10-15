using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EventPhotoFinder.Migrations
{
    /// <inheritdoc />
    public partial class MoRongGoiDichVuVaHanMuc : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "DaDoiSoatDungLuong",
                table: "Studio",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<long>(
                name: "DungLuongToiDaBytes",
                table: "GoiDichVu",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "GiaDichVu",
                table: "GoiDichVu",
                type: "decimal(18,0)",
                precision: 18,
                scale: 0,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SoAlbumHoatDongToiDa",
                table: "GoiDichVu",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SoAnhQuetKhuonMatMoiThang",
                table: "GoiDichVu",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SoLuotTimKhuonMatMoiThang",
                table: "GoiDichVu",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SoNgayHieuLuc",
                table: "GoiDichVu",
                type: "int",
                nullable: false,
                defaultValue: 30);

            migrationBuilder.AddColumn<string>(
                name: "CauHinhGoi",
                table: "DangKyGoi",
                type: "nvarchar(max)",
                maxLength: 8000,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "SuDungGoiThang",
                columns: table => new
                {
                    StudioId = table.Column<int>(type: "int", nullable: false),
                    Thang = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SoAnhQuet = table.Column<int>(type: "int", nullable: false),
                    SoLuotTim = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SuDungGoiThang", x => new { x.StudioId, x.Thang });
                    table.ForeignKey(
                        name: "FK_SuDungGoiThang_Studio_StudioId",
                        column: x => x.StudioId,
                        principalTable: "Studio",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TepLuuTru",
                columns: table => new
                {
                    DuongDan = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    StudioId = table.Column<int>(type: "int", nullable: false),
                    AlbumId = table.Column<int>(type: "int", nullable: true),
                    SoBytes = table.Column<long>(type: "bigint", nullable: false),
                    MaGiuCho = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    GiuChoDen = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TepLuuTru", x => x.DuongDan);
                    table.ForeignKey(
                        name: "FK_TepLuuTru_Studio_StudioId",
                        column: x => x.StudioId,
                        principalTable: "Studio",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TepLuuTru_AlbumId",
                table: "TepLuuTru",
                column: "AlbumId");

            migrationBuilder.CreateIndex(
                name: "IX_TepLuuTru_StudioId",
                table: "TepLuuTru",
                column: "StudioId");
            // Freeze existing entitlements before catalog changes. Do not reactivate disabled legacy plans.
            migrationBuilder.Sql("""
                UPDATE d SET [CauHinhGoi] = (
                    SELECT p.[Id],p.[TenGoi],p.[MoTa],p.[SoAlbumToiDaMoiThang],p.[SoAnhToiDaMoiAlbum],
                        p.[SoNgayLuuToiDa],p.[ChoPhepTimKhuonMat],CAST(1 AS bit) AS [DangHoatDong],
                        p.[GiaDichVu],p.[SoNgayHieuLuc],p.[DungLuongToiDaBytes],p.[SoAlbumHoatDongToiDa],
                        p.[SoAnhQuetKhuonMatMoiThang],p.[SoLuotTimKhuonMatMoiThang]
                    FOR JSON PATH, WITHOUT_ARRAY_WRAPPER, INCLUDE_NULL_VALUES
                ) FROM [DangKyGoi] d JOIN [GoiDichVu] p ON p.[Id]=d.[GoiDichVuId]
                WHERE d.[CauHinhGoi] IS NULL AND p.[DangHoatDong]=1;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SuDungGoiThang");

            migrationBuilder.DropTable(
                name: "TepLuuTru");

            migrationBuilder.DropColumn(
                name: "DaDoiSoatDungLuong",
                table: "Studio");

            migrationBuilder.DropColumn(
                name: "DungLuongToiDaBytes",
                table: "GoiDichVu");

            migrationBuilder.DropColumn(
                name: "GiaDichVu",
                table: "GoiDichVu");

            migrationBuilder.DropColumn(
                name: "SoAlbumHoatDongToiDa",
                table: "GoiDichVu");

            migrationBuilder.DropColumn(
                name: "SoAnhQuetKhuonMatMoiThang",
                table: "GoiDichVu");

            migrationBuilder.DropColumn(
                name: "SoLuotTimKhuonMatMoiThang",
                table: "GoiDichVu");

            migrationBuilder.DropColumn(
                name: "SoNgayHieuLuc",
                table: "GoiDichVu");

            migrationBuilder.DropColumn(
                name: "CauHinhGoi",
                table: "DangKyGoi");
        }
    }
}
