namespace TrueCommerce.Api.Application.Services;

public interface IEventsTriageService
{
    Task<EventsTriageResponse> TriageAsync(EventsTriageRequest request, CancellationToken cancellationToken = default);
}
