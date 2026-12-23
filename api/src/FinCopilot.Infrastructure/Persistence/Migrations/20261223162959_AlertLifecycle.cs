using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinCopilot.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AlertLifecycle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "disabled_alert_types",
                table: "user_settings",
                type: "nvarchar(400)",
                maxLength: 400,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "escalated_at",
                table: "alerts",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "group_key",
                table: "alerts",
                type: "nvarchar(190)",
                maxLength: 190,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "last_seen_at",
                table: "alerts",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "missed_count",
                table: "alerts",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "resolved_at",
                table: "alerts",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "subtype",
                table: "alerts",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at",
                table: "alerts",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_alerts_user_id_group_key",
                table: "alerts",
                columns: new[] { "user_id", "group_key" },
                unique: true,
                filter: "[group_key] IS NOT NULL AND [resolved_at] IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_alerts_user_id_resolved_at",
                table: "alerts",
                columns: new[] { "user_id", "resolved_at" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_alerts_severity",
                table: "alerts",
                sql: "[severity] IN ('info','warning','critical')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_alerts_user_id_group_key",
                table: "alerts");

            migrationBuilder.DropIndex(
                name: "ix_alerts_user_id_resolved_at",
                table: "alerts");

            migrationBuilder.DropCheckConstraint(
                name: "ck_alerts_severity",
                table: "alerts");

            migrationBuilder.DropColumn(
                name: "disabled_alert_types",
                table: "user_settings");

            migrationBuilder.DropColumn(
                name: "escalated_at",
                table: "alerts");

            migrationBuilder.DropColumn(
                name: "group_key",
                table: "alerts");

            migrationBuilder.DropColumn(
                name: "last_seen_at",
                table: "alerts");

            migrationBuilder.DropColumn(
                name: "missed_count",
                table: "alerts");

            migrationBuilder.DropColumn(
                name: "resolved_at",
                table: "alerts");

            migrationBuilder.DropColumn(
                name: "subtype",
                table: "alerts");

            migrationBuilder.DropColumn(
                name: "updated_at",
                table: "alerts");
        }
    }
}
