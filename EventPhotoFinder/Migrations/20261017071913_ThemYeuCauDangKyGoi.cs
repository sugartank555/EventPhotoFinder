using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EventPhotoFinder.Migrations
{
    /// <inheritdoc />
    public partial class ThemYeuCauDangKyGoi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "YeuCauDangKyGoi",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StudioId = table.Column<int>(type: "int", nullable: false),
                    GoiDichVuId = table.Column<int>(type: "int", nullable: false),
                    CauHinhGoi = table.Column<string>(type: "nvarchar(max)", maxLength: 8000, nullable: false),
                    GiaDeXuat = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: true),
                    GiaChot = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: true),
                    CachApDung = table.Column<int>(type: "int", nullable: false),
                    TrangThai = table.Column<int>(type: "int", nullable: false),
                    NgayTao = table.Column<DateTime>(type: "datetime2", nullable: false),
                    HanThanhToan = table.Column<DateTime>(type: "datetime2", nullable: true),
                    NgayThanhToan = table.Column<DateTime>(type: "datetime2", nullable: true),
                    MaGiaoDich = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    DangKyGoiId = table.Column<int>(type: "int", nullable: true),
                    PhienBan = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_YeuCauDangKyGoi", x => x.Id);
                    table.ForeignKey(
                        name: "FK_YeuCauDangKyGoi_DangKyGoi_DangKyGoiId",
                        column: x => x.DangKyGoiId,
                        principalTable: "DangKyGoi",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_YeuCauDangKyGoi_GoiDichVu_GoiDichVuId",
                        column: x => x.GoiDichVuId,
                        principalTable: "GoiDichVu",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_YeuCauDangKyGoi_Studio_StudioId",
                        column: x => x.StudioId,
                        principalTable: "Studio",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LichSuYeuCauGoi",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    YeuCauDangKyGoiId = table.Column<int>(type: "int", nullable: false),
                    NguoiDungId = table.Column<int>(type: "int", nullable: false),
                    NgayTao = table.Column<DateTime>(type: "datetime2", nullable: false),
                    NoiDung = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LichSuYeuCauGoi", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LichSuYeuCauGoi_NguoiDung_NguoiDungId",
                        column: x => x.NguoiDungId,
                        principalTable: "NguoiDung",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LichSuYeuCauGoi_YeuCauDangKyGoi_YeuCauDangKyGoiId",
                        column: x => x.YeuCauDangKyGoiId,
                        principalTable: "YeuCauDangKyGoi",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LichSuYeuCauGoi_NguoiDungId",
                table: "LichSuYeuCauGoi",
                column: "NguoiDungId");

            migrationBuilder.CreateIndex(
                name: "IX_LichSuYeuCauGoi_YeuCauDangKyGoiId",
                table: "LichSuYeuCauGoi",
                column: "YeuCauDangKyGoiId");

            migrationBuilder.CreateIndex(
                name: "IX_YeuCauDangKyGoi_DangKyGoiId",
                table: "YeuCauDangKyGoi",
                column: "DangKyGoiId",
                unique: true,
                filter: "[DangKyGoiId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_YeuCauDangKyGoi_GoiDichVuId",
                table: "YeuCauDangKyGoi",
                column: "GoiDichVuId");

            migrationBuilder.CreateIndex(
                name: "IX_YeuCauDangKyGoi_MaGiaoDich",
                table: "YeuCauDangKyGoi",
                column: "MaGiaoDich",
                unique: true,
                filter: "[MaGiaoDich] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_YeuCauDangKyGoi_StudioId_GoiDichVuId",
                table: "YeuCauDangKyGoi",
                columns: new[] { "StudioId", "GoiDichVuId" },
                unique: true,
                filter: "[TrangThai] IN (0, 1)");

            migrationBuilder.CreateIndex(
                name: "IX_YeuCauDangKyGoi_TrangThai_NgayTao",
                table: "YeuCauDangKyGoi",
                columns: new[] { "TrangThai", "NgayTao" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LichSuYeuCauGoi");

            migrationBuilder.DropTable(
                name: "YeuCauDangKyGoi");
        }
    }
}
