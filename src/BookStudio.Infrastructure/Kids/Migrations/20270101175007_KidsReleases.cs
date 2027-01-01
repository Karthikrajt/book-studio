using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BookStudio.Infrastructure.Kids.Migrations
{
    /// <inheritdoc />
    public partial class KidsReleases : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Titles",
                schema: "kids",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BookId = table.Column<Guid>(type: "uuid", nullable: false),
                    OriginalBookId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Blurb = table.Column<string>(type: "character varying(600)", maxLength: 600, nullable: false),
                    AgeFrom = table.Column<int>(type: "integer", nullable: false),
                    AgeTo = table.Column<int>(type: "integer", nullable: false),
                    Featured = table.Column<bool>(type: "boolean", nullable: false),
                    PreparingSince = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Problem = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    NotInKdpSelectAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    NotInKdpSelectBy = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    AddedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    AddedBy = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Titles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Releases",
                schema: "kids",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TitleId = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<int>(type: "integer", nullable: false),
                    BookVersionNumber = table.Column<int>(type: "integer", nullable: false),
                    Kind = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Blurb = table.Column<string>(type: "character varying(600)", maxLength: 600, nullable: false),
                    Language = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    AgeFrom = table.Column<int>(type: "integer", nullable: false),
                    AgeTo = table.Column<int>(type: "integer", nullable: false),
                    Cover = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    ContentJson = table.Column<string>(type: "jsonb", maxLength: -1, nullable: false),
                    ContentHash = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    PreparedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    PreparedBy = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    State = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    PublishedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    PublishedBy = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    WithdrawnAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    WithdrawnBy = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    WithdrawnWhy = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Releases", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Releases_Titles_TitleId",
                        column: x => x.TitleId,
                        principalSchema: "kids",
                        principalTable: "Titles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReleaseFiles",
                schema: "kids",
                columns: table => new
                {
                    ReleaseId = table.Column<Guid>(type: "uuid", nullable: false),
                    Hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Bytes = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReleaseFiles", x => new { x.ReleaseId, x.Hash });
                    table.ForeignKey(
                        name: "FK_ReleaseFiles_Releases_ReleaseId",
                        column: x => x.ReleaseId,
                        principalSchema: "kids",
                        principalTable: "Releases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ReleaseFiles_Hash",
                schema: "kids",
                table: "ReleaseFiles",
                column: "Hash");

            migrationBuilder.CreateIndex(
                name: "IX_Releases_OnePublished",
                schema: "kids",
                table: "Releases",
                column: "TitleId",
                unique: true,
                filter: "\"State\" = 'Published'");

            migrationBuilder.CreateIndex(
                name: "IX_Releases_TitleId_Number",
                schema: "kids",
                table: "Releases",
                columns: new[] { "TitleId", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Titles_BookId",
                schema: "kids",
                table: "Titles",
                column: "BookId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Titles_OriginalBookId",
                schema: "kids",
                table: "Titles",
                column: "OriginalBookId");

            // A copy of a book never changes: only its state, and who decided it when, may. One that was ever published is never deleted.
            migrationBuilder.Sql("""
                CREATE FUNCTION kids.keep_release() RETURNS trigger LANGUAGE plpgsql AS $$
                DECLARE may text[] := ARRAY['State', 'PublishedAt', 'PublishedBy', 'WithdrawnAt', 'WithdrawnBy', 'WithdrawnWhy'];
                BEGIN
                    IF TG_OP = 'DELETE' THEN
                        IF OLD."PublishedAt" IS NOT NULL THEN RAISE EXCEPTION 'A published release is never deleted'; END IF;
                        RETURN OLD;
                    END IF;
                    IF to_jsonb(OLD) - may <> to_jsonb(NEW) - may OR (OLD."State" <> 'InReview' AND NEW."State" = 'InReview') OR (OLD."State" = 'Replaced' AND NEW."State" <> 'Replaced')
                        OR (OLD."PublishedAt" IS NOT NULL AND NEW."PublishedAt" IS NULL)
                        THEN RAISE EXCEPTION 'A release never changes'; END IF;
                    RETURN NEW;
                END $$;
                CREATE TRIGGER keep_release BEFORE UPDATE OR DELETE ON kids."Releases" FOR EACH ROW EXECUTE FUNCTION kids.keep_release();

                CREATE FUNCTION kids.keep_release_file() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    IF TG_OP = 'UPDATE' OR EXISTS (SELECT 1 FROM kids."Releases" r WHERE r."Id" = OLD."ReleaseId" AND r."PublishedAt" IS NOT NULL)
                        THEN RAISE EXCEPTION 'The files of a release never change'; END IF;
                    RETURN OLD;
                END $$;
                CREATE TRIGGER keep_release_file BEFORE UPDATE OR DELETE ON kids."ReleaseFiles" FOR EACH ROW EXECUTE FUNCTION kids.keep_release_file();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DROP TRIGGER keep_release ON kids."Releases"; DROP TRIGGER keep_release_file ON kids."ReleaseFiles"; DROP FUNCTION kids.keep_release(); DROP FUNCTION kids.keep_release_file();""");

            migrationBuilder.DropTable(
                name: "ReleaseFiles",
                schema: "kids");

            migrationBuilder.DropTable(
                name: "Releases",
                schema: "kids");

            migrationBuilder.DropTable(
                name: "Titles",
                schema: "kids");
        }
    }
}
