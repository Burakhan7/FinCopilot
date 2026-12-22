using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinCopilot.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class KmhRecommendations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "kmh_recommendations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    user_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    account_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    shown_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    kmh_debt = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    transfer_amount = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    horizon_date = table.Column<DateOnly>(type: "date", nullable: false),
                    days = table.Column<int>(type: "int", nullable: false),
                    expected_gain = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    savings_event_id = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    alert_id = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    closed_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_kmh_recommendations", x => x.id);
                    table.CheckConstraint("ck_kmh_recommendations_status", "[status] IN ('open','realized','expired')");
                    table.ForeignKey(
                        name: "fk_kmh_recommendations_accounts_account_id",
                        column: x => x.account_id,
                        principalTable: "accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_kmh_recommendations_account_id",
                table: "kmh_recommendations",
                column: "account_id");

            migrationBuilder.CreateIndex(
                name: "ix_kmh_recommendations_user_id_account_id_status",
                table: "kmh_recommendations",
                columns: new[] { "user_id", "account_id", "status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "kmh_recommendations");
        }
    }
}
