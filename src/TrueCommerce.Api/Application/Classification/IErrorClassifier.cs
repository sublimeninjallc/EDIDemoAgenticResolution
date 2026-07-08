namespace TrueCommerce.Api.Application.Classification;

public interface IErrorClassifier
{
    ErrorCategory Classify(EventsTriageRequest request);

    string Describe(ErrorCategory category);

    string GetRemediation(ErrorCategory category);

    string GetFallbackReason(ErrorCategory category);
}
