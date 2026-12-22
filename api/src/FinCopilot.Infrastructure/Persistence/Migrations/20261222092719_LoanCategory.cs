using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinCopilot.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LoanCategory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 1,
                column: "sort_order",
                value: 10);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 2,
                column: "sort_order",
                value: 20);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 3,
                column: "sort_order",
                value: 30);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 4,
                column: "sort_order",
                value: 40);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 5,
                column: "sort_order",
                value: 50);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 6,
                column: "sort_order",
                value: 60);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 7,
                column: "sort_order",
                value: 70);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 8,
                column: "sort_order",
                value: 80);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 9,
                column: "sort_order",
                value: 90);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 10,
                column: "sort_order",
                value: 100);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 11,
                column: "sort_order",
                value: 110);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 12,
                column: "sort_order",
                value: 120);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 13,
                column: "sort_order",
                value: 130);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 14,
                column: "sort_order",
                value: 140);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 15,
                column: "sort_order",
                value: 150);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 16,
                column: "sort_order",
                value: 160);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 17,
                column: "sort_order",
                value: 170);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 18,
                column: "sort_order",
                value: 180);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 19,
                column: "sort_order",
                value: 190);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 20,
                column: "sort_order",
                value: 200);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 21,
                column: "sort_order",
                value: 210);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 22,
                column: "sort_order",
                value: 220);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 23,
                column: "sort_order",
                value: 230);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 24,
                column: "sort_order",
                value: 240);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 25,
                column: "sort_order",
                value: 250);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 26,
                column: "sort_order",
                value: 260);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 27,
                column: "sort_order",
                value: 270);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 28,
                column: "sort_order",
                value: 280);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 29,
                column: "sort_order",
                value: 290);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 30,
                column: "sort_order",
                value: 300);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 31,
                column: "sort_order",
                value: 310);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 32,
                column: "sort_order",
                value: 320);

            migrationBuilder.InsertData(
                table: "categories",
                columns: new[] { "id", "icon", "is_income", "is_transfer", "name_tr", "parent_id", "slug", "sort_order" },
                values: new object[] { 33, "account_balance_wallet", false, false, "Kredi Ödemesi", null, "kredi-odemesi", 175 });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "categories",
                keyColumn: "id",
                keyValue: 33);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 1,
                column: "sort_order",
                value: 1);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 2,
                column: "sort_order",
                value: 2);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 3,
                column: "sort_order",
                value: 3);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 4,
                column: "sort_order",
                value: 4);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 5,
                column: "sort_order",
                value: 5);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 6,
                column: "sort_order",
                value: 6);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 7,
                column: "sort_order",
                value: 7);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 8,
                column: "sort_order",
                value: 8);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 9,
                column: "sort_order",
                value: 9);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 10,
                column: "sort_order",
                value: 10);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 11,
                column: "sort_order",
                value: 11);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 12,
                column: "sort_order",
                value: 12);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 13,
                column: "sort_order",
                value: 13);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 14,
                column: "sort_order",
                value: 14);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 15,
                column: "sort_order",
                value: 15);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 16,
                column: "sort_order",
                value: 16);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 17,
                column: "sort_order",
                value: 17);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 18,
                column: "sort_order",
                value: 18);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 19,
                column: "sort_order",
                value: 19);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 20,
                column: "sort_order",
                value: 20);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 21,
                column: "sort_order",
                value: 21);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 22,
                column: "sort_order",
                value: 22);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 23,
                column: "sort_order",
                value: 23);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 24,
                column: "sort_order",
                value: 24);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 25,
                column: "sort_order",
                value: 25);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 26,
                column: "sort_order",
                value: 26);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 27,
                column: "sort_order",
                value: 27);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 28,
                column: "sort_order",
                value: 28);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 29,
                column: "sort_order",
                value: 29);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 30,
                column: "sort_order",
                value: 30);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 31,
                column: "sort_order",
                value: 31);

            migrationBuilder.UpdateData(
                table: "categories",
                keyColumn: "id",
                keyValue: 32,
                column: "sort_order",
                value: 32);
        }
    }
}
