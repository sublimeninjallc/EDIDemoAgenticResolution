namespace TrueCommerce.Api.Application.Services;

public interface IAnomalyResolutionService
{
    Task<AnomalyResolutionResponse> ResolveAsync(AnomalyResolutionRequest request, CancellationToken cancellationToken = default);
}
