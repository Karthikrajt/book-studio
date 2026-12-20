using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BookStudio.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPromptStructure : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Category",
                table: "PromptTemplates",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "JsonSchema",
                table: "PromptTemplates",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MaxOutputTokens",
                table: "PromptTemplates",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OutputFormat",
                table: "PromptTemplates",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SampleValues",
                table: "PromptTemplates",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SystemText",
                table: "PromptTemplates",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Temperature",
                table: "PromptTemplates",
                type: "numeric(3,2)",
                precision: 3,
                scale: 2,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Category",
                table: "PromptTemplates");

            migrationBuilder.DropColumn(
                name: "JsonSchema",
                table: "PromptTemplates");

            migrationBuilder.DropColumn(
                name: "MaxOutputTokens",
                table: "PromptTemplates");

            migrationBuilder.DropColumn(
                name: "OutputFormat",
                table: "PromptTemplates");

            migrationBuilder.DropColumn(
                name: "SampleValues",
                table: "PromptTemplates");

            migrationBuilder.DropColumn(
                name: "SystemText",
                table: "PromptTemplates");

            migrationBuilder.DropColumn(
                name: "Temperature",
                table: "PromptTemplates");
        }
    }
}
