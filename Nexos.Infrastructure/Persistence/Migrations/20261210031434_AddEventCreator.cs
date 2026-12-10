using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nexos.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddEventCreator : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CreatedByUserId",
                table: "events",
                type: "uuid",
                nullable: false);

            migrationBuilder.CreateIndex(
                name: "IX_events_CreatedByUserId",
                table: "events",
                column: "CreatedByUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_events_AspNetUsers_CreatedByUserId",
                table: "events",
                column: "CreatedByUserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_events_AspNetUsers_CreatedByUserId",
                table: "events");

            migrationBuilder.DropIndex(
                name: "IX_events_CreatedByUserId",
                table: "events");

            migrationBuilder.DropColumn(
                name: "CreatedByUserId",
                table: "events");
        }
    }
}
