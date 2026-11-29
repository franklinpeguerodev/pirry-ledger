using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PirryLedger.Business.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PersistBusinessDayIssueDeadline : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "issue_deadline_utc",
                table: "bil_business_days",
                type: "timestamp with time zone",
                nullable: true);

            // Reconstruir el corte vigente cuando se abrieron las jornadas existentes.
            migrationBuilder.Sql("""
                UPDATE bil_business_days
                SET issue_deadline_utc = (business_date + 1 + TIME '16:00')
                    AT TIME ZONE 'America/Santo_Domingo'
                """);

            migrationBuilder.AlterColumn<DateTime>(
                name: "issue_deadline_utc",
                table: "bil_business_days",
                type: "timestamp with time zone",
                nullable: false,
                oldClrType: typeof(DateTime),
                oldType: "timestamp with time zone",
                oldNullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "issue_deadline_utc",
                table: "bil_business_days");
        }
    }
}
