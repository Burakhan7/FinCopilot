using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinCopilot.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CardDetailCurrent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "available_limit",
                table: "cards",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "credit_limit",
                table: "cards",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "detail_fetched_at",
                table: "cards",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "next_due_date",
                table: "cards",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "next_statement_date",
                table: "cards",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "period_movement_total",
                table: "cards",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "available_limit",
                table: "cards");

            migrationBuilder.DropColumn(
                name: "credit_limit",
                table: "cards");

            migrationBuilder.DropColumn(
                name: "detail_fetched_at",
                table: "cards");

            migrationBuilder.DropColumn(
                name: "next_due_date",
                table: "cards");

            migrationBuilder.DropColumn(
                name: "next_statement_date",
                table: "cards");

            migrationBuilder.DropColumn(
                name: "period_movement_total",
                table: "cards");
        }
    }
}
