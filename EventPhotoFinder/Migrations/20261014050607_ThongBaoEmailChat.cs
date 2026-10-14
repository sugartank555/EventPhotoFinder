using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EventPhotoFinder.Migrations
{
    /// <inheritdoc />
    public partial class ThongBaoEmailChat : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "EmailChoGui",
                table: "TinNhanChat",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "EmailDaGuiLuc",
                table: "TinNhanChat",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EmailSoLanThu",
                table: "TinNhanChat",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "EmailThuLaiLuc",
                table: "TinNhanChat",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_TinNhanChat_EmailChoGui_EmailThuLaiLuc",
                table: "TinNhanChat",
                columns: new[] { "EmailChoGui", "EmailThuLaiLuc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TinNhanChat_EmailChoGui_EmailThuLaiLuc",
                table: "TinNhanChat");

            migrationBuilder.DropColumn(
                name: "EmailChoGui",
                table: "TinNhanChat");

            migrationBuilder.DropColumn(
                name: "EmailDaGuiLuc",
                table: "TinNhanChat");

            migrationBuilder.DropColumn(
                name: "EmailSoLanThu",
                table: "TinNhanChat");

            migrationBuilder.DropColumn(
                name: "EmailThuLaiLuc",
                table: "TinNhanChat");
        }
    }
}
