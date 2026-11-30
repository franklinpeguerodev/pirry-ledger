using System;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PirryLedger.Core.Audit.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialAuditSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "aud_entries",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    action = table.Column<string>(type: "text", nullable: false),
                    entity = table.Column<string>(type: "text", nullable: false),
                    entity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    occurred_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    before_value = table.Column<JsonElement>(type: "jsonb", nullable: false),
                    after_value = table.Column<JsonElement>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_aud_entries", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_aud_entries_actor_id_occurred_at_utc_id",
                table: "aud_entries",
                columns: new[] { "actor_id", "occurred_at_utc", "id" });

            migrationBuilder.CreateIndex(
                name: "IX_aud_entries_entity_occurred_at_utc_id",
                table: "aud_entries",
                columns: new[] { "entity", "occurred_at_utc", "id" });

            migrationBuilder.CreateIndex(
                name: "IX_aud_entries_occurred_at_utc_id",
                table: "aud_entries",
                columns: new[] { "occurred_at_utc", "id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "aud_entries");
        }
    }
}
