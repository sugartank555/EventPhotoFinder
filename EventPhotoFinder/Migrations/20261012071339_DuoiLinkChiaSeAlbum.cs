using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EventPhotoFinder.Migrations
{
    /// <inheritdoc />
    public partial class DuoiLinkChiaSeAlbum : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DuoiLinkChiaSe",
                table: "Album",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Album_DuoiLinkChiaSe",
                table: "Album",
                column: "DuoiLinkChiaSe",
                unique: true,
                filter: "[DuoiLinkChiaSe] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Album_DuoiLinkChiaSe",
                table: "Album");

            migrationBuilder.DropColumn(
                name: "DuoiLinkChiaSe",
                table: "Album");
        }
    }
}
