using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BookStudio.Infrastructure.Kids.Migrations
{
    /// <inheritdoc />
    public partial class KidsReading : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DailyCounts",
                schema: "kids",
                columns: table => new
                {
                    Day = table.Column<DateOnly>(type: "date", nullable: false),
                    Measure = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    TitleId = table.Column<Guid>(type: "uuid", nullable: false),
                    Count = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DailyCounts", x => new { x.Day, x.Measure, x.TitleId });
                });

            migrationBuilder.CreateTable(
                name: "Favourites",
                schema: "kids",
                columns: table => new
                {
                    UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    TitleId = table.Column<Guid>(type: "uuid", nullable: false),
                    On = table.Column<bool>(type: "boolean", nullable: false),
                    ChangedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Favourites", x => new { x.UserId, x.TitleId });
                    table.ForeignKey(
                        name: "FK_Favourites_Accounts_UserId",
                        column: x => x.UserId,
                        principalSchema: "kids",
                        principalTable: "Accounts",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Favourites_Titles_TitleId",
                        column: x => x.TitleId,
                        principalSchema: "kids",
                        principalTable: "Titles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PageExtras",
                schema: "kids",
                columns: table => new
                {
                    TitleId = table.Column<Guid>(type: "uuid", nullable: false),
                    PageNumber = table.Column<int>(type: "integer", nullable: false),
                    Layout = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Motion = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    SpotsJson = table.Column<string>(type: "jsonb", maxLength: -1, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PageExtras", x => new { x.TitleId, x.PageNumber });
                    table.ForeignKey(
                        name: "FK_PageExtras_Titles_TitleId",
                        column: x => x.TitleId,
                        principalSchema: "kids",
                        principalTable: "Titles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ReadingProgress",
                schema: "kids",
                columns: table => new
                {
                    UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    TitleId = table.Column<Guid>(type: "uuid", nullable: false),
                    LastPage = table.Column<int>(type: "integer", nullable: false),
                    FurthestPage = table.Column<int>(type: "integer", nullable: false),
                    FinishedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ChangedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReadingProgress", x => new { x.UserId, x.TitleId });
                    table.ForeignKey(
                        name: "FK_ReadingProgress_Accounts_UserId",
                        column: x => x.UserId,
                        principalSchema: "kids",
                        principalTable: "Accounts",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ReadingProgress_Titles_TitleId",
                        column: x => x.TitleId,
                        principalSchema: "kids",
                        principalTable: "Titles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Favourites_TitleId",
                schema: "kids",
                table: "Favourites",
                column: "TitleId");

            migrationBuilder.CreateIndex(
                name: "IX_ReadingProgress_TitleId",
                schema: "kids",
                table: "ReadingProgress",
                column: "TitleId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DailyCounts",
                schema: "kids");

            migrationBuilder.DropTable(
                name: "Favourites",
                schema: "kids");

            migrationBuilder.DropTable(
                name: "PageExtras",
                schema: "kids");

            migrationBuilder.DropTable(
                name: "ReadingProgress",
                schema: "kids");
        }
    }
}
