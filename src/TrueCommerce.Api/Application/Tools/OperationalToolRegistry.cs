namespace TrueCommerce.Api.Application.Tools;

public sealed class OperationalToolRegistry : IOperationalToolRegistry
{
    private readonly IReadOnlyDictionary<string, IOperationalTool> _tools;

    public OperationalToolRegistry(IEnumerable<IOperationalTool> tools)
    {
        _tools = tools.ToDictionary(tool => tool.Name, StringComparer.OrdinalIgnoreCase);
    }

    public IReadOnlyCollection<string> ToolNames => _tools.Keys.ToArray();

    public Task<OperationalToolResult> ExecuteAsync(string toolName, OperationalToolContext context, CancellationToken cancellationToken = default)
    {
        if (_tools.TryGetValue(toolName, out var tool))
        {
            return tool.ExecuteAsync(context, cancellationToken);
        }

        return Task.FromResult(new OperationalToolResult
        {
            ToolName = toolName,
            Status = ToolStatus.Skipped,
            Summary = "Tool was not registered in the current local workspace.",
            CompletedAtUtc = DateTimeOffset.UtcNow
        });
    }
}
