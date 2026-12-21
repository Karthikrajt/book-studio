using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BookStudio.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddStoryPageLayout : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "TextPlacement",
                table: "Pages",
                type: "character varying(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "StoryChartApprovedAt",
                table: "BookVersions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "StoryChartAssetId",
                table: "BookVersions",
                type: "uuid",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "TextPlacement",
                table: "Pages");

            migrationBuilder.DropColumn(
                name: "StoryChartApprovedAt",
                table: "BookVersions");

            migrationBuilder.DropColumn(
                name: "StoryChartAssetId",
                table: "BookVersions");
        }
    }
}
