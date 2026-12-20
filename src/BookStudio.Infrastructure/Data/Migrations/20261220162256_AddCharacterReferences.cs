using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BookStudio.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCharacterReferences : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ApprovedAt",
                table: "Characters",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ApprovedBy",
                table: "Characters",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CreatedAt",
                table: "Characters",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<bool>(
                name: "IsBrand",
                table: "Characters",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "LineageId",
                table: "Characters",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<string>(
                name: "State",
                table: "Characters",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "Version",
                table: "Characters",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<Guid>(
                name: "CharacterId",
                table: "Assets",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RedoCount",
                table: "Assets",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "ReferenceCharacterIds",
                table: "Assets",
                type: "character varying(400)",
                maxLength: 400,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "View",
                table: "Assets",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Characters_LineageId_Version",
                table: "Characters",
                columns: new[] { "LineageId", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Assets_CharacterId",
                table: "Assets",
                column: "CharacterId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Characters_LineageId_Version",
                table: "Characters");

            migrationBuilder.DropIndex(
                name: "IX_Assets_CharacterId",
                table: "Assets");

            migrationBuilder.DropColumn(
                name: "ApprovedAt",
                table: "Characters");

            migrationBuilder.DropColumn(
                name: "ApprovedBy",
                table: "Characters");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "Characters");

            migrationBuilder.DropColumn(
                name: "IsBrand",
                table: "Characters");

            migrationBuilder.DropColumn(
                name: "LineageId",
                table: "Characters");

            migrationBuilder.DropColumn(
                name: "State",
                table: "Characters");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "Characters");

            migrationBuilder.DropColumn(
                name: "CharacterId",
                table: "Assets");

            migrationBuilder.DropColumn(
                name: "RedoCount",
                table: "Assets");

            migrationBuilder.DropColumn(
                name: "ReferenceCharacterIds",
                table: "Assets");

            migrationBuilder.DropColumn(
                name: "View",
                table: "Assets");
        }
    }
}
