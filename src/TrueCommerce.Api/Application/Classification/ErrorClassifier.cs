using System.Globalization;

namespace TrueCommerce.Api.Application.Classification;

public sealed class ErrorClassifier : IErrorClassifier
{
    private static readonly IReadOnlyDictionary<ErrorCategory, int> Priority = new Dictionary<ErrorCategory, int>
    {
        [ErrorCategory.UpstreamOutage] = 90,
        [ErrorCategory.AuthenticationFailure] = 80,
        [ErrorCategory.InvalidSchema] = 75,
        [ErrorCategory.MappingFailure] = 70,
        [ErrorCategory.ConnectorTimeout] = 60,
        [ErrorCategory.MissingAcknowledgement] = 55,
        [ErrorCategory.DelayedSync] = 50,
        [ErrorCategory.DuplicatePayload] = 45,
        [ErrorCategory.DataQualityIssue] = 40,
        [ErrorCategory.PartnerInactive] = 35,
        [ErrorCategory.RateLimited] = 30,
        [ErrorCategory.Unknown] = 10
    };

    public ErrorCategory Classify(EventsTriageRequest request)
    {
        if (request?.Events == null || request.Events.Count == 0)
        {
            return ErrorCategory.Unknown;
        }

        var bestCategory = ErrorCategory.Unknown;
        var bestPriority = -1;

        foreach (var eventItem in request.Events)
        {
            var category = Classify(eventItem, request.SourceFormat);
            var priority = Priority[category];
            if (priority > bestPriority)
            {
                bestCategory = category;
                bestPriority = priority;
            }
        }

        if (bestCategory == ErrorCategory.Unknown && request.Events.Count > 1)
        {
            return ErrorCategory.DelayedSync;
        }

        return bestCategory;
    }

    public string Describe(ErrorCategory category) =>
        category switch
        {
            ErrorCategory.MissingAcknowledgement => "Expected acknowledgement was not received within the operational window.",
            ErrorCategory.DelayedSync => "One or more documents were observed later than the expected sync window.",
            ErrorCategory.MappingFailure => "Source data could not be transformed into the canonical contract.",
            ErrorCategory.ConnectorTimeout => "The upstream connector or integration call exceeded its allowed execution time.",
            ErrorCategory.AuthenticationFailure => "Authentication or authorization failed while accessing an upstream system.",
            ErrorCategory.InvalidSchema => "The payload did not satisfy the expected schema or contract validation rules.",
            ErrorCategory.UpstreamOutage => "A remote dependency reported an outage or became unavailable.",
            ErrorCategory.DuplicatePayload => "The same payload was received more than once within the deduplication window.",
            ErrorCategory.DataQualityIssue => "The payload is structurally valid but contains missing or inconsistent business data.",
            ErrorCategory.PartnerInactive => "The partner is inactive or paused and should not be considered healthy.",
            ErrorCategory.RateLimited => "The remote system signaled throttling or a rate limit condition.",
            _ => "Unknown event type: the event did not match a deterministic operational rule and requires manual review."
        };

    public string GetRemediation(ErrorCategory category) =>
        category switch
        {
            ErrorCategory.MissingAcknowledgement => "Check partner acknowledgements, retry delivery, and verify gateway health.",
            ErrorCategory.DelayedSync => "Review the last successful sync with the expected cadence and replay if required.",
            ErrorCategory.MappingFailure => "Review the mapping contract, transformation rules, and source field coverage.",
            ErrorCategory.ConnectorTimeout => "Retry the connector, inspect the target dependency, and reduce batch size if needed.",
            ErrorCategory.AuthenticationFailure => "Rotate credentials, verify access policy, and revalidate the integration principal.",
            ErrorCategory.InvalidSchema => "Validate the payload against the contract and correct any missing or mis-typed fields.",
            ErrorCategory.UpstreamOutage => "Check dependency status, pause retries, and wait for service recovery before replay.",
            ErrorCategory.DuplicatePayload => "Verify deduplication state and suppress the duplicate before reprocessing.",
            ErrorCategory.DataQualityIssue => "Repair the source record and re-run validation before resubmitting.",
            ErrorCategory.PartnerInactive => "Review the partner status and re-enable or suppress further processing until the profile is active.",
            ErrorCategory.RateLimited => "Back off requests, apply retry jitter, and replay after the rate-limit window.",
            _ => "Investigate and escalate for human review to capture the missing operational context."
        };

    public string GetFallbackReason(ErrorCategory category) =>
        category switch
        {
            ErrorCategory.Unknown => "No deterministic rule matched the current event set.",
            _ => "Deterministic classifier selected the category."
        };

    private static ErrorCategory Classify(TriageEventItem item, string sourceFormat)
    {
        if (string.IsNullOrWhiteSpace(item?.RawPayload))
        {
            return ErrorCategory.Unknown;
        }

        var searchText = string.Join(
            " ",
            item.EventType ?? string.Empty,
            item.ExternalReference ?? string.Empty,
            item.RawPayload ?? string.Empty,
            sourceFormat ?? string.Empty)
            .ToLower(CultureInfo.InvariantCulture)
            .Trim();

        if (string.IsNullOrWhiteSpace(searchText))
        {
            return ErrorCategory.Unknown;
        }

        // Check specific upstream/gateway patterns BEFORE generic timeout pattern
        if (searchText.Contains("outage") || searchText.Contains("unavailable") || searchText.Contains("503") ||
            searchText.Contains("gateway timeout") || searchText.Contains("upstream") ||
            searchText.Contains("server down") || searchText.Contains("service unreachable") ||
            searchText.Contains("network unreachable"))
        {
            return ErrorCategory.UpstreamOutage;
        }

        if (searchText.Contains("auth") || searchText.Contains("unauthorized") || searchText.Contains("401") ||
            searchText.Contains("credentials") || searchText.Contains("access denied") ||
            searchText.Contains("permission denied"))
        {
            return ErrorCategory.AuthenticationFailure;
        }

        if (searchText.Contains("schema") || searchText.Contains("validation") || searchText.Contains("xsd") ||
            searchText.Contains("xml parsing") || searchText.Contains("document structure"))
        {
            return ErrorCategory.InvalidSchema;
        }

        if (searchText.Contains("mapping") || searchText.Contains("translation") || searchText.Contains("transform") ||
            searchText.Contains("conversion"))
        {
            return ErrorCategory.MappingFailure;
        }

        if (searchText.Contains("timeout") || searchText.Contains("timed out") ||
            searchText.Contains("connection timeout") || searchText.Contains("request timeout") ||
            searchText.Contains("read timeout"))
        {
            return ErrorCategory.ConnectorTimeout;
        }

        if (searchText.Contains("997") || searchText.Contains("ack") || searchText.Contains("acknowledg"))
        {
            return ErrorCategory.MissingAcknowledgement;
        }

        if (searchText.Contains("duplicate") || searchText.Contains("replay") ||
            searchText.Contains("already processed"))
        {
            return ErrorCategory.DuplicatePayload;
        }

        if (searchText.Contains("quality") || searchText.Contains("missing field") || searchText.Contains("null") ||
            searchText.Contains("required field") || searchText.Contains("invalid data") ||
            searchText.Contains("missing required"))
        {
            return ErrorCategory.DataQualityIssue;
        }

        if (searchText.Contains("inactive") || searchText.Contains("paused") || searchText.Contains("disabled") ||
            searchText.Contains("suspended"))
        {
            return ErrorCategory.PartnerInactive;
        }

        if (searchText.Contains("rate limit") || searchText.Contains("throttle") ||
            searchText.Contains("too many requests") || searchText.Contains("429") || searchText.Contains("quota"))
        {
            return ErrorCategory.RateLimited;
        }

        return ErrorCategory.Unknown;
    }
}
