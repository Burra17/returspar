using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Returspar.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ReceiveOrders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ReceivedAt",
                table: "ReturnOrders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReceivedById",
                table: "ReturnOrders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "ReturnOrders",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.AddColumn<string>(
                name: "ReceiptComment",
                table: "Bearing",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ReceivedAt",
                table: "Bearing",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "StatusChange",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    BearingId = table.Column<int>(type: "integer", nullable: false),
                    FromStatus = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    ToStatus = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    ChangedById = table.Column<string>(type: "text", nullable: false),
                    ChangedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StatusChange", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StatusChange_AspNetUsers_ChangedById",
                        column: x => x.ChangedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StatusChange_Bearing_BearingId",
                        column: x => x.BearingId,
                        principalTable: "Bearing",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ReturnOrders_ReceivedById",
                table: "ReturnOrders",
                column: "ReceivedById");

            migrationBuilder.CreateIndex(
                name: "IX_StatusChange_BearingId_ChangedAt",
                table: "StatusChange",
                columns: new[] { "BearingId", "ChangedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_StatusChange_ChangedById",
                table: "StatusChange",
                column: "ChangedById");

            migrationBuilder.AddForeignKey(
                name: "FK_ReturnOrders_AspNetUsers_ReceivedById",
                table: "ReturnOrders",
                column: "ReceivedById",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // Lager som skapades innan historiken fanns får sin första rad: registrerat av kunden när ordern skapades.
            migrationBuilder.Sql("""
                INSERT INTO "StatusChange" ("BearingId", "FromStatus", "ToStatus", "ChangedById", "ChangedAt")
                SELECT b."Id", NULL, 'Registered', o."CreatedById", o."CreatedAt"
                FROM "Bearing" b JOIN "ReturnOrders" o ON o."Id" = b."ReturnOrderId";
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ReturnOrders_AspNetUsers_ReceivedById",
                table: "ReturnOrders");

            migrationBuilder.DropTable(
                name: "StatusChange");

            migrationBuilder.DropIndex(
                name: "IX_ReturnOrders_ReceivedById",
                table: "ReturnOrders");

            migrationBuilder.DropColumn(
                name: "ReceivedAt",
                table: "ReturnOrders");

            migrationBuilder.DropColumn(
                name: "ReceivedById",
                table: "ReturnOrders");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "ReturnOrders");

            migrationBuilder.DropColumn(
                name: "ReceiptComment",
                table: "Bearing");

            migrationBuilder.DropColumn(
                name: "ReceivedAt",
                table: "Bearing");
        }
    }
}
