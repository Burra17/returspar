using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Returspar.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class WorkQueue : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "OwnerId",
                table: "Bearing",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "StartedAt",
                table: "Bearing",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "Bearing",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.CreateIndex(
                name: "IX_Bearing_OwnerId",
                table: "Bearing",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Bearing_Status_OwnerId_ReceivedAt",
                table: "Bearing",
                columns: new[] { "Status", "OwnerId", "ReceivedAt" });

            migrationBuilder.AddForeignKey(
                name: "FK_Bearing_AspNetUsers_OwnerId",
                table: "Bearing",
                column: "OwnerId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Bearing_AspNetUsers_OwnerId",
                table: "Bearing");

            migrationBuilder.DropIndex(
                name: "IX_Bearing_OwnerId",
                table: "Bearing");

            migrationBuilder.DropIndex(
                name: "IX_Bearing_Status_OwnerId_ReceivedAt",
                table: "Bearing");

            migrationBuilder.DropColumn(
                name: "OwnerId",
                table: "Bearing");

            migrationBuilder.DropColumn(
                name: "StartedAt",
                table: "Bearing");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "Bearing");
        }
    }
}
