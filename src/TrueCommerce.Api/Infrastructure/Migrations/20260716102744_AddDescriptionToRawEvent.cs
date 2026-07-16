using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TrueCommerce.Api.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddDescriptionToRawEvent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Description",
                table: "RawEvents",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.UpdateData(
                table: "RawEvents",
                keyColumn: "Id",
                keyValue: new Guid("d3b9e97f-0df5-4c08-8a83-6cb42e3ae001"),
                column: "Description",
                value: "Expected EDI 997 functional acknowledgement not received within 4 hours of transmission");

            migrationBuilder.UpdateData(
                table: "RawEvents",
                keyColumn: "Id",
                keyValue: new Guid("f8d4a6e2-7f21-4f1f-bf89-aeac11b0e002"),
                column: "Description",
                value: "Payment gateway did not respond; request timeout after 45 seconds");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Description",
                table: "RawEvents");
        }
    }
}
