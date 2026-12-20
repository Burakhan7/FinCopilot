using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinCopilot.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class EnrichmentRuns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "category_model_version",
                table: "transactions",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "category_model_version",
                table: "card_transactions",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "enrichment_runs",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    state = table.Column<string>(type: "varchar(16)", unicode: false, maxLength: 16, nullable: false),
                    rerun_requested = table.Column<bool>(type: "bit", nullable: false),
                    requested_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_enrichment_runs", x => x.user_id);
                    table.CheckConstraint("ck_enrichment_runs_state", "state IN ('queued', 'running')");
                    table.ForeignKey(
                        name: "fk_enrichment_runs_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "enrichment_runs");

            migrationBuilder.DropColumn(
                name: "category_model_version",
                table: "transactions");

            migrationBuilder.DropColumn(
                name: "category_model_version",
                table: "card_transactions");
        }
    }
}
