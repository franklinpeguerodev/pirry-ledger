using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PirryLedger.Core.AccessControl.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RecordPasswordResetOrigin : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "initiated_by_administrator_id",
                table: "ac_recovery_codes",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "origin_recorded",
                table: "ac_recovery_codes",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "initiated_by_administrator_id",
                table: "ac_recovery_codes");

            migrationBuilder.DropColumn(
                name: "origin_recorded",
                table: "ac_recovery_codes");
        }
    }
}
