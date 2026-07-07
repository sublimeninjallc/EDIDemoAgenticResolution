using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace TrueCommerce.Api.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Anomalies",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PartnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TriagedEventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AnomalyType = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Severity = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    DetectedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastObservedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    TargetDueAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CurrentResolutionTraceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Anomalies", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "BroadcasterSettings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    IntervalSeconds = table.Column<int>(type: "int", nullable: false),
                    LastRunAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    NextRunAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ScenarioName = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BroadcasterSettings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CanonicalEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PartnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RawEventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CorrelationId = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SourceSystem = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SourceFormat = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    EventType = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    DocumentType = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    NormalizedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    NormalizedPayloadJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    NormalizedSummary = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CanonicalEvents", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Partners",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PartnerCode = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    PartnerName = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    PartnerTier = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SourceSystem = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Partners", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RawEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PartnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CorrelationId = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SourceSystem = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SourceFormat = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    EventType = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ExternalReference = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ObservedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReceivedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    PayloadJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    PayloadHash = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CanonicalEventId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RawEvents", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ResolutionTraces",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AnomalyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PartnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ResolutionState = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    RecommendedAction = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    EscalationDecision = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Confidence = table.Column<decimal>(type: "decimal(18,4)", nullable: false),
                    TraceSummary = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ModelName = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ModelVersion = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    StartedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CompletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResolutionTraces", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ToolCallRecords",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ResolutionTraceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ToolName = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ToolAction = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    RequestJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ResponseJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Succeeded = table.Column<bool>(type: "bit", nullable: false),
                    StartedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CompletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ToolCallRecords", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TriagedEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CanonicalEventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PartnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CorrelationId = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ErrorCategory = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Severity = table.Column<int>(type: "int", nullable: false),
                    RemediationHint = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    FallbackUsed = table.Column<bool>(type: "bit", nullable: false),
                    ModelName = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ModelVersion = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Confidence = table.Column<decimal>(type: "decimal(18,4)", nullable: false),
                    Summary = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    EvidenceJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TriagedEvents", x => x.Id);
                });

            migrationBuilder.InsertData(
                table: "Anomalies",
                columns: new[] { "Id", "AnomalyType", "CreatedAtUtc", "CurrentResolutionTraceId", "Description", "DetectedAtUtc", "LastObservedAtUtc", "PartnerId", "Severity", "Status", "TargetDueAtUtc", "Title", "TriagedEventId", "UpdatedAtUtc" },
                values: new object[,]
                {
                    { new Guid("93f1d7d4-9b84-4b0b-b7da-7fbcb0a7d102"), "MissingAcknowledgement", new DateTimeOffset(new DateTime(2026, 7, 7, 14, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("93f1d7d4-9b84-4b0b-b7da-7fbcb0a7d202"), "EDI 850 received but expected EDI 997 acknowledgement is missing.", new DateTimeOffset(new DateTime(2026, 7, 7, 14, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 7, 7, 14, 5, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("6b4e43a1-9f2a-48b7-8e2a-5d0b0d4c1e01"), 4, "Open", new DateTimeOffset(new DateTime(2026, 7, 7, 14, 30, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Missing acknowledgement", new Guid("d3b9e97f-0df5-4c08-8a83-6cb42e3ae201"), new DateTimeOffset(new DateTime(2026, 7, 7, 14, 5, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("a5ae4c07-90f3-4710-ac70-70fe713a8d03"), "ConnectorTimeout", new DateTimeOffset(new DateTime(2026, 7, 7, 14, 2, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "ERP connector reported repeated timeout during outbound invoice update.", new DateTimeOffset(new DateTime(2026, 7, 7, 14, 2, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 7, 7, 14, 6, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("28c14b9b-3c5e-4b6d-8d91-6a9a9f90b8ef"), 3, "Investigating", new DateTimeOffset(new DateTime(2026, 7, 7, 15, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Connector timeout", new Guid("f8d4a6e2-7f21-4f1f-bf89-aeac11b0e201"), new DateTimeOffset(new DateTime(2026, 7, 7, 14, 6, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) }
                });

            migrationBuilder.InsertData(
                table: "BroadcasterSettings",
                columns: new[] { "Id", "CreatedAtUtc", "IntervalSeconds", "IsEnabled", "LastRunAtUtc", "NextRunAtUtc", "ScenarioName", "UpdatedAtUtc" },
                values: new object[] { new Guid("e45e1c36-48cb-4f5d-85b7-a9a0413a0b01"), new DateTimeOffset(new DateTime(2026, 7, 7, 13, 55, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 30, false, null, null, "Operational event broadcaster", new DateTimeOffset(new DateTime(2026, 7, 7, 13, 55, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) });

            migrationBuilder.InsertData(
                table: "CanonicalEvents",
                columns: new[] { "Id", "CorrelationId", "CreatedAtUtc", "DocumentType", "EventType", "NormalizedAtUtc", "NormalizedPayloadJson", "NormalizedSummary", "PartnerId", "RawEventId", "SourceFormat", "SourceSystem", "UpdatedAtUtc" },
                values: new object[,]
                {
                    { new Guid("d3b9e97f-0df5-4c08-8a83-6cb42e3ae101"), "SYNC-20260707-001", new DateTimeOffset(new DateTime(2026, 7, 7, 14, 0, 15, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "X12-997", "997Missing", new DateTimeOffset(new DateTime(2026, 7, 7, 14, 0, 15, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "{ \"DocumentType\": \"X12-997\" }", "Expected 997 acknowledgement not observed within SLA window.", new Guid("6b4e43a1-9f2a-48b7-8e2a-5d0b0d4c1e01"), new Guid("d3b9e97f-0df5-4c08-8a83-6cb42e3ae001"), "X12", "EDI Gateway", new DateTimeOffset(new DateTime(2026, 7, 7, 14, 0, 15, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("f8d4a6e2-7f21-4f1f-bf89-aeac11b0e102"), "SYNC-20260707-002", new DateTimeOffset(new DateTime(2026, 7, 7, 14, 2, 8, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Invoice", "Timeout", new DateTimeOffset(new DateTime(2026, 7, 7, 14, 2, 8, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "{ \"DocumentType\": \"Invoice\" }", "Outbound invoice sync retried after connector timeout.", new Guid("28c14b9b-3c5e-4b6d-8d91-6a9a9f90b8ef"), new Guid("f8d4a6e2-7f21-4f1f-bf89-aeac11b0e002"), "JSON", "ERP Connector", new DateTimeOffset(new DateTime(2026, 7, 7, 14, 2, 8, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) }
                });

            migrationBuilder.InsertData(
                table: "Partners",
                columns: new[] { "Id", "CreatedAtUtc", "IsActive", "PartnerCode", "PartnerName", "PartnerTier", "SourceSystem", "UpdatedAtUtc" },
                values: new object[,]
                {
                    { new Guid("28c14b9b-3c5e-4b6d-8d91-6a9a9f90b8ef"), new DateTimeOffset(new DateTime(2026, 7, 6, 13, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), true, "TP2002", "Amazon", "Tier2", "ERP Connector", new DateTimeOffset(new DateTime(2026, 7, 6, 13, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("6b4e43a1-9f2a-48b7-8e2a-5d0b0d4c1e01"), new DateTimeOffset(new DateTime(2026, 7, 6, 13, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), true, "TP1001", "Walmart", "Tier1", "EDI Gateway", new DateTimeOffset(new DateTime(2026, 7, 6, 13, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) }
                });

            migrationBuilder.InsertData(
                table: "RawEvents",
                columns: new[] { "Id", "CanonicalEventId", "CorrelationId", "CreatedAtUtc", "EventType", "ExternalReference", "ObservedAtUtc", "PartnerId", "PayloadHash", "PayloadJson", "ReceivedAtUtc", "SourceFormat", "SourceSystem", "UpdatedAtUtc" },
                values: new object[,]
                {
                    { new Guid("d3b9e97f-0df5-4c08-8a83-6cb42e3ae001"), new Guid("d3b9e97f-0df5-4c08-8a83-6cb42e3ae101"), "SYNC-20260707-001", new DateTimeOffset(new DateTime(2026, 7, 7, 14, 0, 10, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "997Missing", "PO-10492", new DateTimeOffset(new DateTime(2026, 7, 7, 14, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("6b4e43a1-9f2a-48b7-8e2a-5d0b0d4c1e01"), "F5F3E1D9EFC84C5A87E1B5B2F4BE3F01", "ISA*00*...", new DateTimeOffset(new DateTime(2026, 7, 7, 14, 0, 10, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "X12", "EDI Gateway", new DateTimeOffset(new DateTime(2026, 7, 7, 14, 0, 10, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("f8d4a6e2-7f21-4f1f-bf89-aeac11b0e002"), new Guid("f8d4a6e2-7f21-4f1f-bf89-aeac11b0e102"), "SYNC-20260707-002", new DateTimeOffset(new DateTime(2026, 7, 7, 14, 2, 5, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Timeout", "INV-5512", new DateTimeOffset(new DateTime(2026, 7, 7, 14, 2, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("28c14b9b-3c5e-4b6d-8d91-6a9a9f90b8ef"), "79F5E8A1F5A84F4DB0DD5E0B3A6A4C02", "{ \"status\": \"timeout\" }", new DateTimeOffset(new DateTime(2026, 7, 7, 14, 2, 5, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "JSON", "ERP Connector", new DateTimeOffset(new DateTime(2026, 7, 7, 14, 2, 5, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) }
                });

            migrationBuilder.InsertData(
                table: "ResolutionTraces",
                columns: new[] { "Id", "AnomalyId", "CompletedAtUtc", "Confidence", "CreatedAtUtc", "EscalationDecision", "ModelName", "ModelVersion", "PartnerId", "RecommendedAction", "ResolutionState", "StartedAtUtc", "TraceSummary", "UpdatedAtUtc" },
                values: new object[] { new Guid("93f1d7d4-9b84-4b0b-b7da-7fbcb0a7d202"), new Guid("93f1d7d4-9b84-4b0b-b7da-7fbcb0a7d102"), new DateTimeOffset(new DateTime(2026, 7, 7, 14, 10, 30, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 0.91m, new DateTimeOffset(new DateTime(2026, 7, 7, 14, 10, 30, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Human review required", "gpt-5.4-mini", "2026-03-17", new Guid("6b4e43a1-9f2a-48b7-8e2a-5d0b0d4c1e01"), "Check acknowledgements and gateway delivery status.", "Escalated", new DateTimeOffset(new DateTime(2026, 7, 7, 14, 10, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Operational context indicated downstream delivery risk.", new DateTimeOffset(new DateTime(2026, 7, 7, 14, 10, 30, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) });

            migrationBuilder.InsertData(
                table: "ToolCallRecords",
                columns: new[] { "Id", "CompletedAtUtc", "CreatedAtUtc", "RequestJson", "ResolutionTraceId", "ResponseJson", "StartedAtUtc", "Succeeded", "ToolAction", "ToolName", "UpdatedAtUtc" },
                values: new object[] { new Guid("93f1d7d4-9b84-4b0b-b7da-7fbcb0a7d302"), new DateTimeOffset(new DateTime(2026, 7, 7, 14, 10, 5, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 7, 7, 14, 10, 5, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "{ \"PartnerId\": \"6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01\" }", new Guid("93f1d7d4-9b84-4b0b-b7da-7fbcb0a7d202"), "{ \"Status\": \"Degraded\" }", new DateTimeOffset(new DateTime(2026, 7, 7, 14, 10, 3, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), true, "Read", "check_partner_health", new DateTimeOffset(new DateTime(2026, 7, 7, 14, 10, 5, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) });

            migrationBuilder.InsertData(
                table: "TriagedEvents",
                columns: new[] { "Id", "CanonicalEventId", "Confidence", "CorrelationId", "CreatedAtUtc", "ErrorCategory", "EvidenceJson", "FallbackUsed", "ModelName", "ModelVersion", "PartnerId", "RemediationHint", "Severity", "Summary", "UpdatedAtUtc" },
                values: new object[,]
                {
                    { new Guid("d3b9e97f-0df5-4c08-8a83-6cb42e3ae201"), new Guid("d3b9e97f-0df5-4c08-8a83-6cb42e3ae101"), 0.94m, "SYNC-20260707-001", new DateTimeOffset(new DateTime(2026, 7, 7, 14, 0, 20, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "MissingAcknowledgement", "{ \"EventType\": \"997Missing\" }", false, "gpt-5.4-mini", "2026-03-17", new Guid("6b4e43a1-9f2a-48b7-8e2a-5d0b0d4c1e01"), "Check partner acknowledgements and gateway delivery status.", 4, "Acknowledgement is absent beyond SLA window.", new DateTimeOffset(new DateTime(2026, 7, 7, 14, 0, 20, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("f8d4a6e2-7f21-4f1f-bf89-aeac11b0e201"), new Guid("f8d4a6e2-7f21-4f1f-bf89-aeac11b0e102"), 0.89m, "SYNC-20260707-002", new DateTimeOffset(new DateTime(2026, 7, 7, 14, 2, 10, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "ConnectorTimeout", "{ \"EventType\": \"Timeout\" }", false, "gpt-5.4-mini", "2026-03-17", new Guid("28c14b9b-3c5e-4b6d-8d91-6a9a9f90b8ef"), "Retry the connector and inspect source system health.", 3, "Connector timeout interrupted invoice flow.", new DateTimeOffset(new DateTime(2026, 7, 7, 14, 2, 10, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Anomalies");

            migrationBuilder.DropTable(
                name: "BroadcasterSettings");

            migrationBuilder.DropTable(
                name: "CanonicalEvents");

            migrationBuilder.DropTable(
                name: "Partners");

            migrationBuilder.DropTable(
                name: "RawEvents");

            migrationBuilder.DropTable(
                name: "ResolutionTraces");

            migrationBuilder.DropTable(
                name: "ToolCallRecords");

            migrationBuilder.DropTable(
                name: "TriagedEvents");
        }
    }
}
