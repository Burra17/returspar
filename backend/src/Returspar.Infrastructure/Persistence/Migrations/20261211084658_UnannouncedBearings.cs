using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Returspar.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UnannouncedBearings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Unannounced",
                table: "Bearing",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            // Lager som redan finns: bara de som inte stod på ordern har en kommentar från mottagningen (UC-2 3b).
            migrationBuilder.Sql("UPDATE \"Bearing\" SET \"Unannounced\" = TRUE WHERE \"ReceiptComment\" IS NOT NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Unannounced",
                table: "Bearing");
        }
    }
}
