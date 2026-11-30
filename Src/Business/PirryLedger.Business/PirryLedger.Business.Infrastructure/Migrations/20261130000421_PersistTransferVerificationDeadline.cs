using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PirryLedger.Business.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PersistTransferVerificationDeadline : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "verification_due_at_utc",
                table: "bil_invoice_payments",
                type: "timestamp with time zone",
                nullable: true);

            // Las transferencias existentes conservan cuatro períodos exactos de 24 horas.
            migrationBuilder.Sql("""
                UPDATE bil_invoice_payments
                SET verification_due_at_utc = registered_at_utc + INTERVAL '96 hours'
                WHERE method = 1;
                """);

            migrationBuilder.AddCheckConstraint(
                name: "ck_bil_invoice_payments_verification_deadline",
                table: "bil_invoice_payments",
                sql: "(method = 1 AND verification_due_at_utc IS NOT NULL AND verification_due_at_utc > registered_at_utc) OR (method <> 1 AND verification_due_at_utc IS NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_bil_invoice_payments_verification_deadline",
                table: "bil_invoice_payments");

            migrationBuilder.DropColumn(
                name: "verification_due_at_utc",
                table: "bil_invoice_payments");
        }
    }
}
