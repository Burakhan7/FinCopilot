using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinCopilot.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ConsentRenewal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_consents_user_bank_active",
                table: "consents");

            migrationBuilder.CreateIndex(
                name: "ux_consents_user_bank_connected",
                table: "consents",
                columns: new[] { "user_id", "hhs_kod" },
                unique: true,
                filter: "[riza_drm] = 'K'");

            migrationBuilder.CreateIndex(
                name: "ux_consents_user_bank_pending",
                table: "consents",
                columns: new[] { "user_id", "hhs_kod" },
                unique: true,
                filter: "[riza_drm] IN ('B','Y')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_consents_user_bank_connected",
                table: "consents");

            migrationBuilder.DropIndex(
                name: "ux_consents_user_bank_pending",
                table: "consents");

            migrationBuilder.CreateIndex(
                name: "ux_consents_user_bank_active",
                table: "consents",
                columns: new[] { "user_id", "hhs_kod" },
                unique: true,
                filter: "[riza_drm] IN ('B','Y','K')");
        }
    }
}
