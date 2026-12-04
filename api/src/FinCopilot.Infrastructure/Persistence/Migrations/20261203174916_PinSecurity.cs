using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinCopilot.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PinSecurity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ticket_expires_at",
                table: "otp_challenges",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ticket_hash",
                table: "otp_challenges",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ticket_used_at",
                table: "otp_challenges",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_otp_challenges_ticket_hash",
                table: "otp_challenges",
                column: "ticket_hash",
                unique: true,
                filter: "[ticket_hash] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_otp_challenges_ticket_hash",
                table: "otp_challenges");

            migrationBuilder.DropColumn(
                name: "ticket_expires_at",
                table: "otp_challenges");

            migrationBuilder.DropColumn(
                name: "ticket_hash",
                table: "otp_challenges");

            migrationBuilder.DropColumn(
                name: "ticket_used_at",
                table: "otp_challenges");
        }
    }
}
