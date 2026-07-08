namespace TrueCommerce.Api.Application.Tools;

public sealed class CheckPartnerHealthTool : IOperationalTool
{
    public string Name => "check_partner_health";

    public Task<OperationalToolResult> ExecuteAsync(OperationalToolContext context, CancellationToken cancellationToken = default)
    {
        var status = context.ErrorCategory is ErrorCategory.UpstreamOutage or ErrorCategory.AuthenticationFailure
            ? ToolStatus.Failed
            : ToolStatus.Succeeded;

        var summary = status == ToolStatus.Succeeded
            ? $"{context.PartnerName} is operational for the current {context.PartnerTier} workflow."
            : $"{context.PartnerName} reported degradation on the active integration path.";

        return Task.FromResult(new OperationalToolResult
        {
            ToolName = Name,
            Status = status,
            Summary = summary,
            CompletedAtUtc = DateTimeOffset.UtcNow
        });
    }
}
