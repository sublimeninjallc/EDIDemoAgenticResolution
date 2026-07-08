namespace TrueCommerce.Api.Application.Agents;

public interface IResolutionAgentProvider
{
    Task<ResolutionPlan> CreatePlanAsync(OperationalToolContext context, CancellationToken cancellationToken = default);
}
