using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TrueCommerce.Api.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPromptVersionToTraces : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The RowVersion concurrency columns were removed from the model earlier but
            // some databases never had them applied. Guard the drops so the migration is
            // idempotent regardless of the database's actual state.
            foreach (var table in new[]
            {
                "TriagedEvents", "ToolCallRecords", "ResolutionTraces", "RawEvents",
                "Partners", "CanonicalEvents", "BroadcasterSettings", "AuditLogs", "Anomalies"
            })
            {
                migrationBuilder.Sql(
                    $"IF COL_LENGTH('{table}', 'RowVersion') IS NOT NULL ALTER TABLE [{table}] DROP COLUMN [RowVersion];");
            }

            migrationBuilder.AddColumn<string>(
                name: "PromptVersion",
                table: "TriagedEvents",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PromptVersion",
                table: "ResolutionTraces",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.UpdateData(
                table: "ResolutionTraces",
                keyColumn: "Id",
                keyValue: new Guid("93f1d7d4-9b84-4b0b-b7da-7fbcb0a7d202"),
                column: "PromptVersion",
                value: null);

            migrationBuilder.UpdateData(
                table: "TriagedEvents",
                keyColumn: "Id",
                keyValue: new Guid("d3b9e97f-0df5-4c08-8a83-6cb42e3ae201"),
                column: "PromptVersion",
                value: null);

            migrationBuilder.UpdateData(
                table: "TriagedEvents",
                keyColumn: "Id",
                keyValue: new Guid("f8d4a6e2-7f21-4f1f-bf89-aeac11b0e201"),
                column: "PromptVersion",
                value: null);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PromptVersion",
                table: "TriagedEvents");

            migrationBuilder.DropColumn(
                name: "PromptVersion",
                table: "ResolutionTraces");

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "TriagedEvents",
                type: "rowversion",
                rowVersion: true,
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "ToolCallRecords",
                type: "rowversion",
                rowVersion: true,
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "ResolutionTraces",
                type: "rowversion",
                rowVersion: true,
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "RawEvents",
                type: "rowversion",
                rowVersion: true,
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "Partners",
                type: "rowversion",
                rowVersion: true,
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "CanonicalEvents",
                type: "rowversion",
                rowVersion: true,
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "BroadcasterSettings",
                type: "rowversion",
                rowVersion: true,
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "AuditLogs",
                type: "rowversion",
                rowVersion: true,
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "Anomalies",
                type: "rowversion",
                rowVersion: true,
                nullable: true);
        }
    }
}
