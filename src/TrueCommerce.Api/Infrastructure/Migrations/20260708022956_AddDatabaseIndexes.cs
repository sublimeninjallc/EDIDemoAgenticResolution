using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TrueCommerce.Api.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddDatabaseIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "CorrelationId",
                table: "TriagedEvents",
                type: "nvarchar(450)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.CreateIndex(
                name: "IX_TriagedEvents_CorrelationId",
                table: "TriagedEvents",
                column: "CorrelationId");

            migrationBuilder.CreateIndex(
                name: "IX_TriagedEvents_CreatedAtUtc",
                table: "TriagedEvents",
                column: "CreatedAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_TriagedEvents_PartnerId",
                table: "TriagedEvents",
                column: "PartnerId");

            migrationBuilder.CreateIndex(
                name: "IX_TriagedEvents_PartnerId_CreatedAtUtc",
                table: "TriagedEvents",
                columns: new[] { "PartnerId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ToolCallRecords_ResolutionTraceId",
                table: "ToolCallRecords",
                column: "ResolutionTraceId");

            migrationBuilder.CreateIndex(
                name: "IX_ResolutionTraces_AnomalyId",
                table: "ResolutionTraces",
                column: "AnomalyId");

            migrationBuilder.CreateIndex(
                name: "IX_ResolutionTraces_CreatedAtUtc",
                table: "ResolutionTraces",
                column: "CreatedAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_ResolutionTraces_PartnerId",
                table: "ResolutionTraces",
                column: "PartnerId");

            migrationBuilder.CreateIndex(
                name: "IX_ResolutionTraces_PartnerId_CreatedAtUtc",
                table: "ResolutionTraces",
                columns: new[] { "PartnerId", "CreatedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TriagedEvents_CorrelationId",
                table: "TriagedEvents");

            migrationBuilder.DropIndex(
                name: "IX_TriagedEvents_CreatedAtUtc",
                table: "TriagedEvents");

            migrationBuilder.DropIndex(
                name: "IX_TriagedEvents_PartnerId",
                table: "TriagedEvents");

            migrationBuilder.DropIndex(
                name: "IX_TriagedEvents_PartnerId_CreatedAtUtc",
                table: "TriagedEvents");

            migrationBuilder.DropIndex(
                name: "IX_ToolCallRecords_ResolutionTraceId",
                table: "ToolCallRecords");

            migrationBuilder.DropIndex(
                name: "IX_ResolutionTraces_AnomalyId",
                table: "ResolutionTraces");

            migrationBuilder.DropIndex(
                name: "IX_ResolutionTraces_CreatedAtUtc",
                table: "ResolutionTraces");

            migrationBuilder.DropIndex(
                name: "IX_ResolutionTraces_PartnerId",
                table: "ResolutionTraces");

            migrationBuilder.DropIndex(
                name: "IX_ResolutionTraces_PartnerId_CreatedAtUtc",
                table: "ResolutionTraces");

            migrationBuilder.AlterColumn<string>(
                name: "CorrelationId",
                table: "TriagedEvents",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(450)");
        }
    }
}
