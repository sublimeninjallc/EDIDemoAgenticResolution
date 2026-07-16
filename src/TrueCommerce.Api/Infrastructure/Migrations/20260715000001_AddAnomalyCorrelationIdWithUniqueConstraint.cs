using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TrueCommerce.Api.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddAnomalyCorrelationIdWithUniqueConstraint : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Add CorrelationId column to Anomalies table
            migrationBuilder.AddColumn<string>(
                name: "CorrelationId",
                table: "Anomalies",
                type: "nvarchar(450)",
                nullable: false,
                defaultValue: "");

            // Update existing seeded anomalies with their correlation IDs BEFORE creating the unique index
            migrationBuilder.UpdateData(
                table: "Anomalies",
                keyColumn: "Id",
                keyValue: new Guid("93f1d7d4-9b84-4b0b-b7da-7fbcb0a7d102"),
                column: "CorrelationId",
                value: "SYNC-20260707-001");

            migrationBuilder.UpdateData(
                table: "Anomalies",
                keyColumn: "Id",
                keyValue: new Guid("a5ae4c07-90f3-4710-ac70-70fe713a8d03"),
                column: "CorrelationId",
                value: "SYNC-20260707-002");

            // Create unique index on (PartnerId, CorrelationId) to prevent race conditions
            // This ensures that only one anomaly can be created per (partner, correlation) pair
            migrationBuilder.CreateIndex(
                name: "IX_Anomalies_PartnerId_CorrelationId",
                table: "Anomalies",
                columns: new[] { "PartnerId", "CorrelationId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Drop the unique index
            migrationBuilder.DropIndex(
                name: "IX_Anomalies_PartnerId_CorrelationId",
                table: "Anomalies");

            // Remove the CorrelationId column
            migrationBuilder.DropColumn(
                name: "CorrelationId",
                table: "Anomalies");
        }
    }
}
