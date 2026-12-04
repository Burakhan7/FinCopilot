using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace FinCopilot.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class FinancialParameters : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<decimal>(
                name: "late_interest_rate",
                table: "user_settings",
                type: "decimal(9,6)",
                precision: 9,
                scale: 6,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "decimal(19,4)",
                oldPrecision: 19,
                oldScale: 4,
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "kmh_rate",
                table: "user_settings",
                type: "decimal(9,6)",
                precision: 9,
                scale: 6,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "decimal(19,4)",
                oldPrecision: 19,
                oldScale: 4,
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "card_interest_rate",
                table: "user_settings",
                type: "decimal(9,6)",
                precision: 9,
                scale: 6,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "decimal(19,4)",
                oldPrecision: 19,
                oldScale: 4,
                oldNullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "safety_buffer",
                table: "user_settings",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                defaultValue: 1000m);

            migrationBuilder.CreateTable(
                name: "financial_parameters",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    key = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    value = table.Column<decimal>(type: "decimal(19,6)", precision: 19, scale: 6, nullable: false),
                    effective_from = table.Column<DateOnly>(type: "date", nullable: false),
                    source = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_financial_parameters", x => x.id);
                });

            migrationBuilder.InsertData(
                table: "financial_parameters",
                columns: new[] { "id", "effective_from", "key", "source", "value" },
                values: new object[,]
                {
                    { 1, new DateOnly(2026, 10, 1), "card_interest_rate_tier1", "TCMB azami faiz oranları, 01.10.2026", 0.0325m },
                    { 2, new DateOnly(2026, 10, 1), "card_interest_rate_tier2", "TCMB azami faiz oranları, 01.10.2026", 0.0375m },
                    { 3, new DateOnly(2026, 10, 1), "card_interest_rate_tier3", "TCMB azami faiz oranları, 01.10.2026", 0.0425m },
                    { 4, new DateOnly(2026, 10, 1), "card_interest_tier1_limit", "TCMB azami faiz oranları, 01.10.2026", 30000m },
                    { 5, new DateOnly(2026, 10, 1), "card_interest_tier2_limit", "TCMB azami faiz oranları, 01.10.2026", 180000m },
                    { 6, new DateOnly(2026, 10, 1), "card_late_rate_tier1", "TCMB azami faiz oranları, 01.10.2026", 0.0355m },
                    { 7, new DateOnly(2026, 10, 1), "card_late_rate_tier2", "TCMB azami faiz oranları, 01.10.2026", 0.0405m },
                    { 8, new DateOnly(2026, 10, 1), "card_late_rate_tier3", "TCMB azami faiz oranları, 01.10.2026", 0.0455m },
                    { 9, new DateOnly(2026, 10, 1), "kmh_rate", "TCMB azami faiz oranları, 01.10.2026", 0.0425m },
                    { 10, new DateOnly(2026, 10, 1), "kmh_late_rate", "TCMB azami faiz oranları, 01.10.2026", 0.0455m },
                    { 11, new DateOnly(2026, 10, 1), "min_payment_rate_low", "BDDK asgari ödeme kararı, Ekim 2026 (eşik 50.000 → 100.000)", 0.20m },
                    { 12, new DateOnly(2026, 10, 1), "min_payment_rate_high", "BDDK asgari ödeme kararı, Ekim 2026 (eşik 50.000 → 100.000)", 0.40m },
                    { 13, new DateOnly(2026, 10, 1), "min_payment_limit_threshold", "BDDK asgari ödeme kararı, Ekim 2026 (eşik 50.000 → 100.000)", 100000m },
                    { 14, new DateOnly(2026, 10, 1), "kmh_bsmv", "Vergi mevzuatı: faiz tutarı üzerinden BSMV %15 + KKDF %15; KMH: Yapı Kredi ürün ücretleri, DenizBank Taksitli KMH formu", 0.15m },
                    { 15, new DateOnly(2026, 10, 1), "kmh_kkdf", "Vergi mevzuatı: faiz tutarı üzerinden BSMV %15 + KKDF %15; KMH: Yapı Kredi ürün ücretleri, DenizBank Taksitli KMH formu", 0.15m },
                    { 16, new DateOnly(2026, 10, 1), "card_bsmv", "Vergi mevzuatı: faiz tutarı üzerinden BSMV %15 + KKDF %15", 0.15m },
                    { 17, new DateOnly(2026, 10, 1), "card_kkdf", "Vergi mevzuatı: faiz tutarı üzerinden BSMV %15 + KKDF %15", 0.15m }
                });

            migrationBuilder.CreateIndex(
                name: "ix_financial_parameters_key_effective_from",
                table: "financial_parameters",
                columns: new[] { "key", "effective_from" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "financial_parameters");

            migrationBuilder.DropColumn(
                name: "safety_buffer",
                table: "user_settings");

            migrationBuilder.AlterColumn<decimal>(
                name: "late_interest_rate",
                table: "user_settings",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "decimal(9,6)",
                oldPrecision: 9,
                oldScale: 6,
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "kmh_rate",
                table: "user_settings",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "decimal(9,6)",
                oldPrecision: 9,
                oldScale: 6,
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "card_interest_rate",
                table: "user_settings",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "decimal(9,6)",
                oldPrecision: 9,
                oldScale: 6,
                oldNullable: true);
        }
    }
}
