using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TrueCommerce.Api.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddStatusToRawEvent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "RawEvents",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.UpdateData(
                table: "RawEvents",
                keyColumn: "Id",
                keyValue: new Guid("d3b9e97f-0df5-4c08-8a83-6cb42e3ae001"),
                column: "Status",
                value: "Pending");

            migrationBuilder.UpdateData(
                table: "RawEvents",
                keyColumn: "Id",
                keyValue: new Guid("f8d4a6e2-7f21-4f1f-bf89-aeac11b0e002"),
                column: "Status",
                value: "Pending");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Status",
                table: "RawEvents");
        }
    }
}
