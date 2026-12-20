using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinCopilot.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CardMatching : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_installments_card_transaction_id",
                table: "installments");

            migrationBuilder.AddColumn<bool>(
                name: "is_cancelled",
                table: "installments",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "installment_of_card_transaction_id",
                table: "card_transactions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "refund_of_card_transaction_id",
                table: "card_transactions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "spending_at",
                table: "card_transactions",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_installments_card_transaction_id_installment_no",
                table: "installments",
                columns: new[] { "card_transaction_id", "installment_no" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_card_transactions_installment_of_card_transaction_id",
                table: "card_transactions",
                column: "installment_of_card_transaction_id",
                filter: "[installment_of_card_transaction_id] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_card_transactions_refund_of_card_transaction_id",
                table: "card_transactions",
                column: "refund_of_card_transaction_id",
                filter: "[refund_of_card_transaction_id] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "fk_card_transactions_card_transactions_installment_of_card_transaction_id",
                table: "card_transactions",
                column: "installment_of_card_transaction_id",
                principalTable: "card_transactions",
                principalColumn: "id");

            migrationBuilder.AddForeignKey(
                name: "fk_card_transactions_card_transactions_refund_of_card_transaction_id",
                table: "card_transactions",
                column: "refund_of_card_transaction_id",
                principalTable: "card_transactions",
                principalColumn: "id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_card_transactions_card_transactions_installment_of_card_transaction_id",
                table: "card_transactions");

            migrationBuilder.DropForeignKey(
                name: "fk_card_transactions_card_transactions_refund_of_card_transaction_id",
                table: "card_transactions");

            migrationBuilder.DropIndex(
                name: "ix_installments_card_transaction_id_installment_no",
                table: "installments");

            migrationBuilder.DropIndex(
                name: "ix_card_transactions_installment_of_card_transaction_id",
                table: "card_transactions");

            migrationBuilder.DropIndex(
                name: "ix_card_transactions_refund_of_card_transaction_id",
                table: "card_transactions");

            migrationBuilder.DropColumn(
                name: "is_cancelled",
                table: "installments");

            migrationBuilder.DropColumn(
                name: "installment_of_card_transaction_id",
                table: "card_transactions");

            migrationBuilder.DropColumn(
                name: "refund_of_card_transaction_id",
                table: "card_transactions");

            migrationBuilder.DropColumn(
                name: "spending_at",
                table: "card_transactions");

            migrationBuilder.CreateIndex(
                name: "ix_installments_card_transaction_id",
                table: "installments",
                column: "card_transaction_id");
        }
    }
}
