namespace TrueCommerce.Api.Application.Tools;

public sealed class OpenInternalTicketTool : IOperationalTool
{
    public string Name => "open_internal_ticket";

    public Task<OperationalToolResult> ExecuteAsync(OperationalToolContext context, CancellationToken cancellationToken = default)
    {
        var ticketId = $"INC-{context.AnomalyId.ToString("N")[..8].ToUpperInvariant()}";
        var summary = $"Internal ticket {ticketId} opened for {context.PartnerName} and linked to {context.CorrelationId}.";

        return Task.FromResult(new OperationalToolResult
        {
            ToolName = Name,
            Status = ToolStatus.Succeeded,
            Summary = summary,
            CompletedAtUtc = DateTimeOffset.UtcNow
        });
    }
}
