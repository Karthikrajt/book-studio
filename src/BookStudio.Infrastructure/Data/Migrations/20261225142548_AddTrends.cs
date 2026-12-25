using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BookStudio.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddTrends : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Source",
                table: "BookProposals",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "Planner");

            migrationBuilder.AddColumn<string>(
                name: "TrendJson",
                table: "BookProposals",
                type: "text",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "TrendRuns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Day = table.Column<DateOnly>(type: "date", nullable: false),
                    ByHand = table.Column<bool>(type: "boolean", nullable: false),
                    StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Outcome = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    CostInr = table.Column<decimal>(type: "numeric(12,4)", precision: 12, scale: 4, nullable: false),
                    ProposalId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TrendRuns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TrendRuns_BookProposals_ProposalId",
                        column: x => x.ProposalId,
                        principalTable: "BookProposals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TrendRuns_Day",
                table: "TrendRuns",
                column: "Day",
                unique: true,
                filter: "NOT \"ByHand\"");

            migrationBuilder.CreateIndex(
                name: "IX_TrendRuns_ProposalId",
                table: "TrendRuns",
                column: "ProposalId");

            migrationBuilder.CreateIndex(
                name: "IX_TrendRuns_StartedAt",
                table: "TrendRuns",
                column: "StartedAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TrendRuns");

            migrationBuilder.DropColumn(
                name: "Source",
                table: "BookProposals");

            migrationBuilder.DropColumn(
                name: "TrendJson",
                table: "BookProposals");
        }
    }
}
