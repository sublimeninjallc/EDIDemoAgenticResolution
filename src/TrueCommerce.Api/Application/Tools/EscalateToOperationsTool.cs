namespace TrueCommerce.Api.Application.Tools;

public sealed class EscalateToOperationsTool : IOperationalTool
{
    public string Name => "escalate_to_operations";

    public Task<OperationalToolResult> ExecuteAsync(OperationalToolContext context, CancellationToken cancellationToken = default)
    {
        var summary = $"Operations escalation recorded for {context.PartnerName} with severity {context.Severity}.";

        return Task.FromResult(new OperationalToolResult
        {
            ToolName = Name,
            Status = ToolStatus.Succeeded,
            Summary = summary,
            CompletedAtUtc = DateTimeOffset.UtcNow
        });
    }
}
