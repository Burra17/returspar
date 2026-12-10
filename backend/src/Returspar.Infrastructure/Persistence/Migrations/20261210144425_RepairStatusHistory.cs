using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Returspar.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RepairStatusHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Mottagningen i US-2.1 sparade FromStatus = null när lagrets historik inte var inläst. Ett lager
            // som togs emot eller saknades efter att ha registrerats kom alltid från Registrerad.
            migrationBuilder.Sql("""
                UPDATE "StatusChange" AS c
                SET "FromStatus" = 'Registered'
                WHERE c."FromStatus" IS NULL
                  AND c."ToStatus" IN ('Received', 'Missing')
                  AND EXISTS (
                      SELECT 1 FROM "StatusChange" AS r
                      WHERE r."BearingId" = c."BearingId" AND r."ToStatus" = 'Registered' AND r."Id" < c."Id");
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Inget att backa: från-statusen var fel, och den rätta går inte att skilja från den felaktiga i efterhand.
        }
    }
}
