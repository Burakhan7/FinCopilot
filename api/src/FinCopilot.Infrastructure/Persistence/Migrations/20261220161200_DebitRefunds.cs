using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinCopilot.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DebitRefunds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "refund_of_transaction_id",
                table: "transactions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "spending_at",
                table: "transactions",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_transactions_refund_of_transaction_id",
                table: "transactions",
                column: "refund_of_transaction_id",
                filter: "[refund_of_transaction_id] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "fk_transactions_transactions_refund_of_transaction_id",
                table: "transactions",
                column: "refund_of_transaction_id",
                principalTable: "transactions",
                principalColumn: "id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_transactions_transactions_refund_of_transaction_id",
                table: "transactions");

            migrationBuilder.DropIndex(
                name: "ix_transactions_refund_of_transaction_id",
                table: "transactions");

            migrationBuilder.DropColumn(
                name: "refund_of_transaction_id",
                table: "transactions");

            migrationBuilder.DropColumn(
                name: "spending_at",
                table: "transactions");
        }
    }
}
