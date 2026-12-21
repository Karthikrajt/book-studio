using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BookStudio.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddBookEditions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "EditionOfId",
                table: "Books",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Books_EditionOfId",
                table: "Books",
                column: "EditionOfId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Books_EditionOfId",
                table: "Books");

            migrationBuilder.DropColumn(
                name: "EditionOfId",
                table: "Books");
        }
    }
}
