using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TrueCommerce.Api.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddResolutionFieldsToAnomaly : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ResolutionOutcome",
                table: "Anomalies",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ResolutionStatus",
                table: "Anomalies",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ResolvedAtUtc",
                table: "Anomalies",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.UpdateData(
                table: "Anomalies",
                keyColumn: "Id",
                keyValue: new Guid("93f1d7d4-9b84-4b0b-b7da-7fbcb0a7d102"),
                columns: new[] { "ResolutionOutcome", "ResolutionStatus", "ResolvedAtUtc" },
                values: new object[] { null, "Open", null });

            migrationBuilder.UpdateData(
                table: "Anomalies",
                keyColumn: "Id",
                keyValue: new Guid("a5ae4c07-90f3-4710-ac70-70fe713a8d03"),
                columns: new[] { "ResolutionOutcome", "ResolutionStatus", "ResolvedAtUtc" },
                values: new object[] { null, "Open", null });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ResolutionOutcome",
                table: "Anomalies");

            migrationBuilder.DropColumn(
                name: "ResolutionStatus",
                table: "Anomalies");

            migrationBuilder.DropColumn(
                name: "ResolvedAtUtc",
                table: "Anomalies");
        }
    }
}
