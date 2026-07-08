namespace TrueCommerce.Api.Application.Tools;

public interface IOperationalToolRegistry
{
    IReadOnlyCollection<string> ToolNames { get; }

    Task<OperationalToolResult> ExecuteAsync(string toolName, OperationalToolContext context, CancellationToken cancellationToken = default);
}
