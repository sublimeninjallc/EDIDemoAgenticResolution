namespace TrueCommerce.Api.Application.Tools;

public interface IOperationalTool
{
    string Name { get; }

    Task<OperationalToolResult> ExecuteAsync(OperationalToolContext context, CancellationToken cancellationToken = default);
}
