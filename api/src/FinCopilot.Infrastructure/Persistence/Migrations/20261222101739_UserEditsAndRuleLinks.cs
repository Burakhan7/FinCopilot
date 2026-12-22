using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinCopilot.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UserEditsAndRuleLinks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_recurring_items_user_id_counterparty_key",
                table: "recurring_items");

            migrationBuilder.AddColumn<Guid>(
                name: "category_rule_id",
                table: "transactions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "amount_user_set",
                table: "recurring_items",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "name_user_set",
                table: "recurring_items",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "type_user_set",
                table: "recurring_items",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "category_rule_id",
                table: "card_transactions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_transactions_category_rule_id",
                table: "transactions",
                column: "category_rule_id");

            migrationBuilder.CreateIndex(
                name: "ix_recurring_items_user_id_counterparty_key_period_days",
                table: "recurring_items",
                columns: new[] { "user_id", "counterparty_key", "period_days" },
                unique: true,
                filter: "counterparty_key IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_card_transactions_category_rule_id",
                table: "card_transactions",
                column: "category_rule_id");

            migrationBuilder.AddForeignKey(
                name: "fk_card_transactions_user_category_rules_category_rule_id",
                table: "card_transactions",
                column: "category_rule_id",
                principalTable: "user_category_rules",
                principalColumn: "id");

            migrationBuilder.AddForeignKey(
                name: "fk_transactions_user_category_rules_category_rule_id",
                table: "transactions",
                column: "category_rule_id",
                principalTable: "user_category_rules",
                principalColumn: "id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_card_transactions_user_category_rules_category_rule_id",
                table: "card_transactions");

            migrationBuilder.DropForeignKey(
                name: "fk_transactions_user_category_rules_category_rule_id",
                table: "transactions");

            migrationBuilder.DropIndex(
                name: "ix_transactions_category_rule_id",
                table: "transactions");

            migrationBuilder.DropIndex(
                name: "ix_recurring_items_user_id_counterparty_key_period_days",
                table: "recurring_items");

            migrationBuilder.DropIndex(
                name: "ix_card_transactions_category_rule_id",
                table: "card_transactions");

            migrationBuilder.DropColumn(
                name: "category_rule_id",
                table: "transactions");

            migrationBuilder.DropColumn(
                name: "amount_user_set",
                table: "recurring_items");

            migrationBuilder.DropColumn(
                name: "name_user_set",
                table: "recurring_items");

            migrationBuilder.DropColumn(
                name: "type_user_set",
                table: "recurring_items");

            migrationBuilder.DropColumn(
                name: "category_rule_id",
                table: "card_transactions");

            migrationBuilder.CreateIndex(
                name: "ix_recurring_items_user_id_counterparty_key",
                table: "recurring_items",
                columns: new[] { "user_id", "counterparty_key" },
                unique: true,
                filter: "counterparty_key IS NOT NULL");
        }
    }
}
