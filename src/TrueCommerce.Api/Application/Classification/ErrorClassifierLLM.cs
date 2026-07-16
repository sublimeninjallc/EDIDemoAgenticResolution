using System.Text.Json;
using Azure.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace TrueCommerce.Api.Application.Classification;

/// <summary>
/// LLM-based error classifier using Azure OpenAI to classify events into error categories.
/// Falls back to rule-based classification if LLM calls fail.
/// </summary>
public sealed class ErrorClassifierLLM : IErrorClassifier
{
    private readonly FoundryRuntimeOptions _options;
    private readonly IErrorClassifier _fallbackClassifier;
    private readonly ILogger<ErrorClassifierLLM> _logger;
    private HttpClient? _httpClient;
    private string? _accessToken;
    private DateTime _tokenExpiry;
    private readonly object _clientLock = new();

    private const string SystemPrompt = """
        You are an expert error classification system for B2B EDI and API integration platforms.
        Your task is to classify operational events into one of these categories:
        - MissingAcknowledgement: Expected 997/997 acknowledgement not received
        - DelayedSync: Documents arrived later than expected sync window
        - ConnectorTimeout: Remote connector exceeded execution time limit
        - AuthenticationFailure: Auth/authz failed accessing upstream system
        - InvalidSchema: Payload violated schema/contract validation rules
        - DuplicatePayload: Same payload received multiple times
        - DataQualityIssue: Payload valid but missing required business fields
        - UpstreamOutage: Remote dependency unavailable or reported outage

        For each request, return JSON with:
        {
          "category": "one of the above",
          "confidence": 0.0-1.0,
          "reasoning": "brief explanation"
        }

        Always return valid JSON. If unsure, pick the closest match and reduce confidence.
        """;

    public ErrorClassifierLLM(
        IOptions<FoundryRuntimeOptions> options,
        IErrorClassifier fallbackClassifier,
        ILogger<ErrorClassifierLLM> logger)
    {
        _options = options.Value;
        _fallbackClassifier = fallbackClassifier;
        _logger = logger;
        _tokenExpiry = DateTime.MinValue;
    }

    /// <summary>
    /// Classify events using Azure OpenAI LLM with fallback to deterministic rules.
    /// </summary>
    public ErrorCategory Classify(EventsTriageRequest request)
    {
        try
        {
            if (!IsConfigured())
            {
                _logger.LogWarning("Azure OpenAI not configured, falling back to rule-based classification");
                return _fallbackClassifier.Classify(request);
            }

            var eventSummary = BuildEventSummary(request);

            try
            {
                // Use Task.Wait with timeout to block properly on async operation
                var task = CallLlmAsync(eventSummary);
                if (!task.Wait(TimeSpan.FromSeconds(10)))
                {
                    _logger.LogWarning("LLM classification timeout, using fallback");
                    return _fallbackClassifier.Classify(request);
                }
                // Get result from completed task
                var response = task.Result;
                var category = ParseClassificationResponse(response);
                _logger.LogInformation("LLM classification succeeded: {Category}", category);
                return category;
            }
            catch (AggregateException ex) when (ex.InnerException is TimeoutException)
            {
                _logger.LogWarning("LLM classification timeout, using fallback");
                return _fallbackClassifier.Classify(request);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "LLM classification failed, using fallback");
                return _fallbackClassifier.Classify(request);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "LLM classification failed, falling back to rule-based classification");
            return _fallbackClassifier.Classify(request);
        }
    }

    public string Describe(ErrorCategory category) =>
        _fallbackClassifier.Describe(category);

    public string GetRemediation(ErrorCategory category) =>
        _fallbackClassifier.GetRemediation(category);

    public string GetFallbackReason(ErrorCategory category) =>
        _fallbackClassifier.GetFallbackReason(category);

    private bool IsConfigured()
    {
        return !string.IsNullOrWhiteSpace(_options.Endpoint) &&
               !string.IsNullOrWhiteSpace(_options.Deployment);
    }

    private HttpClient GetOrCreateHttpClient()
    {
        lock (_clientLock)
        {
            if (_httpClient != null)
            {
                return _httpClient;
            }

            _httpClient = new HttpClient();
            _logger.LogInformation("HTTP client created for Azure OpenAI: {Endpoint}", _options.Endpoint);
            return _httpClient;
        }
    }

    private async Task<string> GetAccessTokenAsync()
    {
        lock (_clientLock)
        {
            if (!string.IsNullOrWhiteSpace(_accessToken) && DateTime.UtcNow < _tokenExpiry.AddMinutes(-5))
            {
                return _accessToken;
            }
        }

        var credential = new DefaultAzureCredential();
        var tokenResult = await credential.GetTokenAsync(
            new Azure.Core.TokenRequestContext(new[] { "https://cognitiveservices.azure.com/.default" }));

        lock (_clientLock)
        {
            _accessToken = tokenResult.Token;
            _tokenExpiry = tokenResult.ExpiresOn.UtcDateTime;
            _logger.LogDebug("Refreshed Azure access token");

            return _accessToken;
        }
    }

    private static string BuildEventSummary(EventsTriageRequest request)
    {
        return string.Join("\n", request.Events.Select(e =>
            $"- Type: {e.EventType}, Reference: {e.ExternalReference}, Payload: {e.RawPayload}"));
    }

    private async Task<string> CallLlmAsync(string eventSummary)
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(_options.TimeoutSeconds));

        try
        {
            var client = GetOrCreateHttpClient();

            // v1 chat-completions endpoint: deployment goes in the body as "model".
            // This model family rejects the legacy max_tokens/top_p parameters.
            var endpoint = _options.Endpoint.TrimEnd('/');
            var url = $"{endpoint}/chat/completions";

            var requestBody = new
            {
                model = _options.Deployment,
                messages = new object[]
                {
                    new { role = "system", content = SystemPrompt },
                    new { role = "user", content = $"Classify these events:\n{eventSummary}\n\nProvide response as JSON." }
                },
                temperature = 0.2,
                max_completion_tokens = 500
            };

            var request = new HttpRequestMessage(HttpMethod.Post, url)
            {
                Content = new StringContent(
                    JsonSerializer.Serialize(requestBody),
                    System.Text.Encoding.UTF8,
                    "application/json")
            };

            // Prefer the configured API key (local dev); fall back to Azure AD tokens
            // for managed-identity deployments.
            if (!string.IsNullOrWhiteSpace(_options.ApiKey))
            {
                request.Headers.Add("api-key", _options.ApiKey);
            }
            else
            {
                var token = await GetAccessTokenAsync();
                request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
            }

            var response = await client.SendAsync(request, cts.Token);
            response.EnsureSuccessStatusCode();

            var responseContent = await response.Content.ReadAsStringAsync(cts.Token);
            _logger.LogDebug("LLM raw response: {Response}", responseContent);

            // Parse the response to extract the message content
            using var doc = JsonDocument.Parse(responseContent);
            var root = doc.RootElement;

            if (root.TryGetProperty("choices", out var choicesElement) && choicesElement.ValueKind == JsonValueKind.Array)
            {
                var firstChoice = choicesElement.EnumerateArray().FirstOrDefault();
                if (firstChoice.TryGetProperty("message", out var messageElement))
                {
                    if (messageElement.TryGetProperty("content", out var contentElement))
                    {
                        var content = contentElement.GetString();
                        if (!string.IsNullOrWhiteSpace(content))
                        {
                            return content;
                        }
                    }
                }
            }

            throw new InvalidOperationException("Empty response from LLM");
        }
        catch (OperationCanceledException)
        {
            throw new TimeoutException($"LLM classification timed out after {_options.TimeoutSeconds} seconds");
        }
    }

    private ErrorCategory ParseClassificationResponse(string response)
    {
        try
        {
            var jsonStart = response.IndexOf('{');
            var jsonEnd = response.LastIndexOf('}');

            if (jsonStart >= 0 && jsonEnd > jsonStart)
            {
                var jsonString = response[jsonStart..(jsonEnd + 1)];
                var doc = JsonDocument.Parse(jsonString);
                var root = doc.RootElement;

                if (root.TryGetProperty("category", out var categoryElement))
                {
                    var categoryStr = categoryElement.GetString();
                    if (Enum.TryParse<ErrorCategory>(categoryStr, ignoreCase: true, out var category))
                    {
                        return category;
                    }
                }
            }

            throw new InvalidOperationException($"Could not parse LLM classification: {response}");
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException($"LLM returned invalid JSON: {response}", ex);
        }
    }
}
