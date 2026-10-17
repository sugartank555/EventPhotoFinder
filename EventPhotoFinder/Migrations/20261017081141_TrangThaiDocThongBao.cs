using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EventPhotoFinder.Migrations
{
    /// <inheritdoc />
    public partial class TrangThaiDocThongBao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TrangThaiDocChat",
                columns: table => new
                {
                    NguoiDungId = table.Column<int>(type: "int", nullable: false),
                    ThoAnhId = table.Column<int>(type: "int", nullable: false),
                    TinNhanCuoiDaDoc = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TrangThaiDocChat", x => new { x.NguoiDungId, x.ThoAnhId });
                    table.ForeignKey(
                        name: "FK_TrangThaiDocChat_NguoiDung_NguoiDungId",
                        column: x => x.NguoiDungId,
                        principalTable: "NguoiDung",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TrangThaiDocChat_NguoiDung_ThoAnhId",
                        column: x => x.ThoAnhId,
                        principalTable: "NguoiDung",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "YeuCauGoiDaXem",
                columns: table => new
                {
                    NguoiDungId = table.Column<int>(type: "int", nullable: false),
                    YeuCauDangKyGoiId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_YeuCauGoiDaXem", x => new { x.NguoiDungId, x.YeuCauDangKyGoiId });
                    table.ForeignKey(
                        name: "FK_YeuCauGoiDaXem_NguoiDung_NguoiDungId",
                        column: x => x.NguoiDungId,
                        principalTable: "NguoiDung",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_YeuCauGoiDaXem_YeuCauDangKyGoi_YeuCauDangKyGoiId",
                        column: x => x.YeuCauDangKyGoiId,
                        principalTable: "YeuCauDangKyGoi",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TrangThaiDocChat_ThoAnhId",
                table: "TrangThaiDocChat",
                column: "ThoAnhId");

            migrationBuilder.CreateIndex(
                name: "IX_YeuCauGoiDaXem_YeuCauDangKyGoiId",
                table: "YeuCauGoiDaXem",
                column: "YeuCauDangKyGoiId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TrangThaiDocChat");

            migrationBuilder.DropTable(
                name: "YeuCauGoiDaXem");
        }
    }
}
