using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PirryLedger.Core.AccessControl.Infrastructure;

#nullable disable

namespace PirryLedger.Core.AccessControl.Infrastructure.Migrations;

[DbContext(typeof(AccessControlDbContext))]
[Migration("20261129225210_AddPasswordResetOrigin")]
public partial class AddPasswordResetOrigin : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "initiated_by_user_id",
            table: "ac_recovery_codes",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "origin",
            table: "ac_recovery_codes",
            type: "character varying(20)",
            maxLength: 20,
            nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "initiated_by_user_id",
            table: "ac_recovery_codes");

        migrationBuilder.DropColumn(
            name: "origin",
            table: "ac_recovery_codes");
    }
}
