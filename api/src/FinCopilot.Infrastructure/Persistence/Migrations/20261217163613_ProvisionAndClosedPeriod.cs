using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinCopilot.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ProvisionAndClosedPeriod : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "last_closed_period_end",
                table: "cards",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "last_seen_in_provision_at",
                table: "card_transactions",
                type: "datetimeoffset",
                nullable: true);

            // Önceden yazılmış bekleyen provizyonlar: son görülme bilinmiyor, işlem tarihi kabul edilir.
            migrationBuilder.Sql("UPDATE card_transactions SET last_seen_in_provision_at = occurred_at WHERE status = 'pending';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "last_closed_period_end",
                table: "cards");

            migrationBuilder.DropColumn(
                name: "last_seen_in_provision_at",
                table: "card_transactions");
        }
    }
}
