using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinCopilot.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MerchantMccDictionary : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "dictionary_learned",
                table: "transactions",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "merchant_mcc_dictionary",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    merchant_key = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    clean_name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    mcc = table.Column<string>(type: "char(4)", unicode: false, fixedLength: true, maxLength: 4, nullable: false),
                    seen_count = table.Column<int>(type: "int", nullable: false),
                    distinct_users = table.Column<int>(type: "int", nullable: false),
                    first_seen_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    last_seen_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    conflict = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_merchant_mcc_dictionary", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_merchant_mcc_dictionary_merchant_key",
                table: "merchant_mcc_dictionary",
                column: "merchant_key",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "merchant_mcc_dictionary");

            migrationBuilder.DropColumn(
                name: "dictionary_learned",
                table: "transactions");
        }
    }
}
