using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BookStudio.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class MoveBooksToBrandPenName : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // "Little Lotus Books" was a stand-in pen name. Books not yet sent to a store move to the owner's brand.
            migrationBuilder.Sql("""
                UPDATE "Books" SET "PenName" = 'Dhi-Ruv’s Adventure'
                WHERE "PenName" = 'Little Lotus Books'
                  AND "Status" IN ('Idea', 'IdeaApproved', 'Generating', 'ChecksFailed', 'DraftReady', 'DraftApproved', 'ListingReady', 'ListingApproved', 'Rejected');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Nothing to undo: the old name was only a placeholder.
        }
    }
}
