using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EventPhotoFinder.Migrations
{
    /// <inheritdoc />
    public partial class ThemLiveChat : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TinNhanChat",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ThoAnhId = table.Column<int>(type: "int", nullable: false),
                    NguoiGuiId = table.Column<int>(type: "int", nullable: false),
                    TuQuanTriVien = table.Column<bool>(type: "bit", nullable: false),
                    NoiDung = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    NgayGui = table.Column<DateTime>(type: "datetime2", nullable: false),
                    MaYeuCau = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TinNhanChat", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TinNhanChat_NguoiDung_NguoiGuiId",
                        column: x => x.NguoiGuiId,
                        principalTable: "NguoiDung",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TinNhanChat_NguoiDung_ThoAnhId",
                        column: x => x.ThoAnhId,
                        principalTable: "NguoiDung",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TinNhanChat_NguoiGuiId_MaYeuCau",
                table: "TinNhanChat",
                columns: new[] { "NguoiGuiId", "MaYeuCau" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TinNhanChat_ThoAnhId_Id",
                table: "TinNhanChat",
                columns: new[] { "ThoAnhId", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TinNhanChat");
        }
    }
}
