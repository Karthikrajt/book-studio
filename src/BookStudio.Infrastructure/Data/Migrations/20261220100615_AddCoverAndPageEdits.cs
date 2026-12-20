using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BookStudio.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCoverAndPageEdits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "RedoSubject",
                table: "Pages",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BackCoverText",
                table: "BookVersions",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CoverColour",
                table: "BookVersions",
                type: "character varying(9)",
                maxLength: 9,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CoverPageNumber",
                table: "BookVersions",
                type: "integer",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RedoSubject",
                table: "Pages");

            migrationBuilder.DropColumn(
                name: "BackCoverText",
                table: "BookVersions");

            migrationBuilder.DropColumn(
                name: "CoverColour",
                table: "BookVersions");

            migrationBuilder.DropColumn(
                name: "CoverPageNumber",
                table: "BookVersions");
        }
    }
}
