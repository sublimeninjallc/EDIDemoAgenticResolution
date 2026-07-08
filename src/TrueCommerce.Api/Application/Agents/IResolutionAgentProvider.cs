namespace TrueCommerce.Api.Application.Agents;

public interface IResolutionAgentProvider
{
    Task<EventsTriageResponse> TriageAsync(EventsTriageRequest request, CancellationToken cancellationToken = default);
    Task<AnomalyResolutionResponse> ResolveAsync(AnomalyResolutionRequest request, CancellationToken cancellationToken = default);
    Task<ResolutionPlan> CreatePlanAsync(OperationalToolContext context, CancellationToken cancellationToken = default);
}
