using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BookStudio.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCoverPictureChecks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CheckNotes",
                table: "Assets",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "CheckPassed",
                table: "Assets",
                type: "boolean",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CheckNotes",
                table: "Assets");

            migrationBuilder.DropColumn(
                name: "CheckPassed",
                table: "Assets");
        }
    }
}
