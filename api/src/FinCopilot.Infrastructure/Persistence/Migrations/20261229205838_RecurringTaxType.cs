using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinCopilot.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RecurringTaxType : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_recurring_items_type",
                table: "recurring_items");

            migrationBuilder.AddCheckConstraint(
                name: "ck_recurring_items_type",
                table: "recurring_items",
                sql: "type IN ('subscription','rent','dues','salary','bill','loan','tax','transfer_in','transfer_out','own_transfer','other')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_recurring_items_type",
                table: "recurring_items");

            migrationBuilder.AddCheckConstraint(
                name: "ck_recurring_items_type",
                table: "recurring_items",
                sql: "type IN ('subscription','rent','dues','salary','bill','loan','transfer_in','transfer_out','own_transfer','other')");
        }
    }
}
