using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinCopilot.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CardFieldsMccMatching : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "category_reason",
                table: "transactions",
                type: "nvarchar(400)",
                maxLength: 400,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "match_source",
                table: "transactions",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "mcc",
                table: "transactions",
                type: "char(4)",
                unicode: false,
                fixedLength: true,
                maxLength: 4,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "merchant_name_clean",
                table: "transactions",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "category_reason",
                table: "card_transactions",
                type: "nvarchar(400)",
                maxLength: 400,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "donem_degeri",
                table: "card_transactions",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "installment_period",
                table: "card_transactions",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_provisional",
                table: "card_transactions",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "matched_transaction_id",
                table: "card_transactions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "mcc",
                table: "card_transactions",
                type: "char(4)",
                unicode: false,
                fixedLength: true,
                maxLength: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "orig_amount",
                table: "card_transactions",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "orig_currency",
                table: "card_transactions",
                type: "nvarchar(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "settled_by_card_transaction_id",
                table: "card_transactions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "status",
                table: "card_transactions",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "posted");

            migrationBuilder.AddColumn<decimal>(
                name: "total_installment_amount",
                table: "card_transactions",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "next_due_date",
                table: "card_statements",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "next_statement_date",
                table: "card_statements",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "remaining_debt",
                table: "card_statements",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "remaining_installments",
                table: "card_statements",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "remaining_min_payment",
                table: "card_statements",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "source",
                table: "card_statements",
                type: "nvarchar(4)",
                maxLength: 4,
                nullable: false,
                defaultValue: "");

            // Veri taşıma (İP4-3d-5): işyeri adı açıklamaya, döviz JSON'u sütunlara; eski sütunlar sonra silinir.
            migrationBuilder.Sql("""
                UPDATE card_transactions SET description_raw = merchant_raw
                    WHERE description_raw IS NULL AND merchant_raw IS NOT NULL;
                UPDATE card_transactions SET
                    orig_amount = TRY_CAST(JSON_VALUE(fx_info, '$.orijinalTutar') AS decimal(19,4)),
                    orig_currency = LEFT(JSON_VALUE(fx_info, '$.orijinalParaBirimi'), 3)
                    WHERE fx_info IS NOT NULL;
                """);

            migrationBuilder.DropCheckConstraint(
                name: "ck_card_transactions_fx_info_json",
                table: "card_transactions");

            migrationBuilder.DropColumn(
                name: "fx_info",
                table: "card_transactions");

            migrationBuilder.DropColumn(
                name: "isl_turu",
                table: "card_transactions");

            migrationBuilder.DropColumn(
                name: "merchant_raw",
                table: "card_transactions");

            migrationBuilder.CreateTable(
                name: "card_installment_schedule",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    card_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    donem_degeri = table.Column<int>(type: "int", nullable: false),
                    amount = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    fetched_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_card_installment_schedule", x => x.id);
                    table.CheckConstraint("ck_card_installment_schedule_donem", "[donem_degeri] BETWEEN 1 AND 18");
                    table.ForeignKey(
                        name: "fk_card_installment_schedule_cards_card_id",
                        column: x => x.card_id,
                        principalTable: "cards",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "mcc_categories",
                columns: table => new
                {
                    mcc = table.Column<string>(type: "char(4)", unicode: false, fixedLength: true, maxLength: 4, nullable: false),
                    category_id = table.Column<int>(type: "int", nullable: false),
                    is_precise = table.Column<bool>(type: "bit", nullable: false),
                    source = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_mcc_categories", x => x.mcc);
                    table.ForeignKey(
                        name: "fk_mcc_categories_categories_category_id",
                        column: x => x.category_id,
                        principalTable: "categories",
                        principalColumn: "id");
                });

            migrationBuilder.CreateIndex(
                name: "ix_card_transactions_card_id_status",
                table: "card_transactions",
                columns: new[] { "card_id", "status" },
                filter: "[is_provisional] = 1");

            migrationBuilder.CreateIndex(
                name: "ix_card_transactions_matched_transaction_id",
                table: "card_transactions",
                column: "matched_transaction_id",
                unique: true,
                filter: "[matched_transaction_id] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_card_transactions_settled_by_card_transaction_id",
                table: "card_transactions",
                column: "settled_by_card_transaction_id",
                filter: "[settled_by_card_transaction_id] IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_card_transactions_status",
                table: "card_transactions",
                sql: "[status] IN ('posted', 'pending', 'settled', 'cancelled') AND ([status] = 'posted' OR [is_provisional] = 1)");

            migrationBuilder.CreateIndex(
                name: "ix_card_installment_schedule_card_id_donem_degeri",
                table: "card_installment_schedule",
                columns: new[] { "card_id", "donem_degeri" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_mcc_categories_category_id",
                table: "mcc_categories",
                column: "category_id");

            migrationBuilder.AddForeignKey(
                name: "fk_card_transactions_card_transactions_settled_by_card_transaction_id",
                table: "card_transactions",
                column: "settled_by_card_transaction_id",
                principalTable: "card_transactions",
                principalColumn: "id");

            migrationBuilder.AddForeignKey(
                name: "fk_card_transactions_transactions_matched_transaction_id",
                table: "card_transactions",
                column: "matched_transaction_id",
                principalTable: "transactions",
                principalColumn: "id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "fx_info",
                table: "card_transactions",
                type: "nvarchar(max)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "isl_turu",
                table: "card_transactions",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "merchant_raw",
                table: "card_transactions",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_card_transactions_fx_info_json",
                table: "card_transactions",
                sql: "[fx_info] IS NULL OR ISJSON([fx_info]) = 1");
            migrationBuilder.Sql("""
                UPDATE card_transactions SET fx_info =
                    (SELECT orig_amount AS orijinalTutar, orig_currency AS orijinalParaBirimi FOR JSON PATH, WITHOUT_ARRAY_WRAPPER)
                    WHERE orig_amount IS NOT NULL;
                """);

            migrationBuilder.DropForeignKey(
                name: "fk_card_transactions_card_transactions_settled_by_card_transaction_id",
                table: "card_transactions");

            migrationBuilder.DropForeignKey(
                name: "fk_card_transactions_transactions_matched_transaction_id",
                table: "card_transactions");

            migrationBuilder.DropTable(
                name: "card_installment_schedule");

            migrationBuilder.DropTable(
                name: "mcc_categories");

            migrationBuilder.DropIndex(
                name: "ix_card_transactions_card_id_status",
                table: "card_transactions");

            migrationBuilder.DropIndex(
                name: "ix_card_transactions_matched_transaction_id",
                table: "card_transactions");

            migrationBuilder.DropIndex(
                name: "ix_card_transactions_settled_by_card_transaction_id",
                table: "card_transactions");

            migrationBuilder.DropCheckConstraint(
                name: "ck_card_transactions_status",
                table: "card_transactions");

            migrationBuilder.DropColumn(
                name: "category_reason",
                table: "transactions");

            migrationBuilder.DropColumn(
                name: "match_source",
                table: "transactions");

            migrationBuilder.DropColumn(
                name: "mcc",
                table: "transactions");

            migrationBuilder.DropColumn(
                name: "merchant_name_clean",
                table: "transactions");

            migrationBuilder.DropColumn(
                name: "category_reason",
                table: "card_transactions");

            migrationBuilder.DropColumn(
                name: "donem_degeri",
                table: "card_transactions");

            migrationBuilder.DropColumn(
                name: "installment_period",
                table: "card_transactions");

            migrationBuilder.DropColumn(
                name: "is_provisional",
                table: "card_transactions");

            migrationBuilder.DropColumn(
                name: "matched_transaction_id",
                table: "card_transactions");

            migrationBuilder.DropColumn(
                name: "mcc",
                table: "card_transactions");

            migrationBuilder.DropColumn(
                name: "orig_amount",
                table: "card_transactions");

            migrationBuilder.DropColumn(
                name: "orig_currency",
                table: "card_transactions");

            migrationBuilder.DropColumn(
                name: "settled_by_card_transaction_id",
                table: "card_transactions");

            migrationBuilder.DropColumn(
                name: "status",
                table: "card_transactions");

            migrationBuilder.DropColumn(
                name: "total_installment_amount",
                table: "card_transactions");

            migrationBuilder.DropColumn(
                name: "next_due_date",
                table: "card_statements");

            migrationBuilder.DropColumn(
                name: "next_statement_date",
                table: "card_statements");

            migrationBuilder.DropColumn(
                name: "remaining_debt",
                table: "card_statements");

            migrationBuilder.DropColumn(
                name: "remaining_installments",
                table: "card_statements");

            migrationBuilder.DropColumn(
                name: "remaining_min_payment",
                table: "card_statements");

            migrationBuilder.DropColumn(
                name: "source",
                table: "card_statements");

        }
    }
}
