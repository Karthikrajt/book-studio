using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BookStudio.Infrastructure.Kids.Migrations
{
    /// <inheritdoc />
    public partial class KidsVoices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "MusicId",
                schema: "kids",
                table: "Titles",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "HasVoice",
                schema: "kids",
                table: "Releases",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Type",
                schema: "kids",
                table: "ReleaseFiles",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "image/webp");

            migrationBuilder.CreateTable(
                name: "Sounds",
                schema: "kids",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Bytes = table.Column<int>(type: "integer", nullable: false),
                    Ms = table.Column<int>(type: "integer", nullable: false),
                    Source = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Licence = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    AddedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    AddedBy = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Sounds", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Voices",
                schema: "kids",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TitleId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Ai = table.Column<bool>(type: "boolean", nullable: false),
                    ConsentAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ConsentBy = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Voices", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Voices_Titles_TitleId",
                        column: x => x.TitleId,
                        principalSchema: "kids",
                        principalTable: "Titles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "VoiceClips",
                schema: "kids",
                columns: table => new
                {
                    VoiceId = table.Column<Guid>(type: "uuid", nullable: false),
                    PageNumber = table.Column<int>(type: "integer", nullable: false),
                    WordsHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Bytes = table.Column<int>(type: "integer", nullable: false),
                    Ms = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VoiceClips", x => new { x.VoiceId, x.PageNumber });
                    table.ForeignKey(
                        name: "FK_VoiceClips_Voices_VoiceId",
                        column: x => x.VoiceId,
                        principalSchema: "kids",
                        principalTable: "Voices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_VoiceClips_Hash",
                schema: "kids",
                table: "VoiceClips",
                column: "Hash");

            migrationBuilder.CreateIndex(
                name: "IX_Voices_TitleId",
                schema: "kids",
                table: "Voices",
                column: "TitleId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Sounds",
                schema: "kids");

            migrationBuilder.DropTable(
                name: "VoiceClips",
                schema: "kids");

            migrationBuilder.DropTable(
                name: "Voices",
                schema: "kids");

            migrationBuilder.DropColumn(
                name: "MusicId",
                schema: "kids",
                table: "Titles");

            migrationBuilder.DropColumn(
                name: "HasVoice",
                schema: "kids",
                table: "Releases");

            migrationBuilder.DropColumn(
                name: "Type",
                schema: "kids",
                table: "ReleaseFiles");
        }
    }
}
