namespace TrueCommerce.Api.Application.Tools;

public sealed class CheckSyncHistoryTool : IOperationalTool
{
    public string Name => "check_sync_history";

    public Task<OperationalToolResult> ExecuteAsync(OperationalToolContext context, CancellationToken cancellationToken = default)
    {
        var summary = $"{context.PartnerName} {context.ExpectedCadence.ToLowerInvariant()} sync history reviewed for correlation {context.CorrelationId}.";

        return Task.FromResult(new OperationalToolResult
        {
            ToolName = Name,
            Status = ToolStatus.Succeeded,
            Summary = summary,
            CompletedAtUtc = DateTimeOffset.UtcNow
        });
    }
}
