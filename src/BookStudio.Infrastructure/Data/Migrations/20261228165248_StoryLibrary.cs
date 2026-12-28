using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BookStudio.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class StoryLibrary : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "LibraryStoryIds",
                table: "Books",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LibraryStoryIds",
                table: "Books");
        }
    }
}
