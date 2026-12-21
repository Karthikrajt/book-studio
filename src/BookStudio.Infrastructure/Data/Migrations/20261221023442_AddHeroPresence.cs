using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BookStudio.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddHeroPresence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "WithHeroes",
                table: "Pages",
                type: "boolean",
                nullable: false,
                // Pages made before the hero choice all have the heroes.
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "HeroPresence",
                table: "Books",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                // Books made before the hero choice have the heroes on every page.
                defaultValue: "EveryPage");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "WithHeroes",
                table: "Pages");

            migrationBuilder.DropColumn(
                name: "HeroPresence",
                table: "Books");
        }
    }
}
