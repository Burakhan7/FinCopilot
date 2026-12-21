using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinCopilot.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RecurringItemsLifecycle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<decimal>(
                name: "amount_tolerance",
                table: "recurring_items",
                type: "decimal(5,4)",
                precision: 5,
                scale: 4,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(19,4)",
                oldPrecision: 19,
                oldScale: 4);

            migrationBuilder.AddColumn<string>(
                name: "activity",
                table: "recurring_items",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "active");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "amount_changed_at",
                table: "recurring_items",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "amount_variable",
                table: "recurring_items",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "direction",
                table: "recurring_items",
                type: "char(1)",
                unicode: false,
                fixedLength: true,
                maxLength: 1,
                nullable: false,
                defaultValue: "B");

            migrationBuilder.AddColumn<decimal>(
                name: "forecast_amount",
                table: "recurring_items",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "occurrences",
                table: "recurring_items",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "previous_amount",
                table: "recurring_items",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "price_increase",
                table: "recurring_items",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "ix_recurring_items_user_id_counterparty_key",
                table: "recurring_items",
                columns: new[] { "user_id", "counterparty_key" },
                unique: true,
                filter: "counterparty_key IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_recurring_items_activity",
                table: "recurring_items",
                sql: "activity IN ('active','overdue','inactive')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_recurring_items_direction",
                table: "recurring_items",
                sql: "direction IN ('A','B')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_recurring_items_status",
                table: "recurring_items",
                sql: "status IN ('suggested','confirmed','rejected','manual')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_recurring_items_type",
                table: "recurring_items",
                sql: "type IN ('subscription','rent','dues','salary','bill','loan','transfer_in','transfer_out','other')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_recurring_items_user_id_counterparty_key",
                table: "recurring_items");

            migrationBuilder.DropCheckConstraint(
                name: "ck_recurring_items_activity",
                table: "recurring_items");

            migrationBuilder.DropCheckConstraint(
                name: "ck_recurring_items_direction",
                table: "recurring_items");

            migrationBuilder.DropCheckConstraint(
                name: "ck_recurring_items_status",
                table: "recurring_items");

            migrationBuilder.DropCheckConstraint(
                name: "ck_recurring_items_type",
                table: "recurring_items");

            migrationBuilder.DropColumn(
                name: "activity",
                table: "recurring_items");

            migrationBuilder.DropColumn(
                name: "amount_changed_at",
                table: "recurring_items");

            migrationBuilder.DropColumn(
                name: "amount_variable",
                table: "recurring_items");

            migrationBuilder.DropColumn(
                name: "direction",
                table: "recurring_items");

            migrationBuilder.DropColumn(
                name: "forecast_amount",
                table: "recurring_items");

            migrationBuilder.DropColumn(
                name: "occurrences",
                table: "recurring_items");

            migrationBuilder.DropColumn(
                name: "previous_amount",
                table: "recurring_items");

            migrationBuilder.DropColumn(
                name: "price_increase",
                table: "recurring_items");

            migrationBuilder.AlterColumn<decimal>(
                name: "amount_tolerance",
                table: "recurring_items",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(5,4)",
                oldPrecision: 5,
                oldScale: 4);
        }
    }
}
