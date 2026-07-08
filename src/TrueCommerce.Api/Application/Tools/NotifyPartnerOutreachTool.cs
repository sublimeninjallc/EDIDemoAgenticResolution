namespace TrueCommerce.Api.Application.Tools;

public sealed class NotifyPartnerOutreachTool : IOperationalTool
{
    public string Name => "notify_partner_outreach";

    public Task<OperationalToolResult> ExecuteAsync(OperationalToolContext context, CancellationToken cancellationToken = default)
    {
        var summary = $"Outreach queued for {context.PartnerName} because the incident exceeds the normal automated threshold.";

        return Task.FromResult(new OperationalToolResult
        {
            ToolName = Name,
            Status = ToolStatus.Succeeded,
            Summary = summary,
            CompletedAtUtc = DateTimeOffset.UtcNow
        });
    }
}
