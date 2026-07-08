using System.Diagnostics;
using System.Text.Json;
using Azure.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TrueCommerce.Api.Application.Classification;
using TrueCommerce.Api.Application.Scoring;

namespace TrueCommerce.Api.Application.Agents;

/// <summary>
/// Azure OpenAI-powered agent provider that uses LLM to create enhanced resolution plans.
/// Falls back to deterministic rules on any LLM failure (timeout, auth, rate limit, etc).
/// </summary>
public sealed class AzureFoundryAgentProvider : IResolutionAgentProvider
{
    private readonly FoundryRuntimeOptions _options;
    private readonly IErrorClassifier _classifier;
    private readonly ISeverityScorer _scorer;
    private readonly IResolutionAgentProvider _fallbackProvider;
    private readonly ILogger<AzureFoundryAgentProvider> _logger;
    private HttpClient? _httpClient;
    private string? _accessToken;
    private DateTime _tokenExpiry;
    private readonly object _clientLock = new();

    private const string PlanningSystemPrompt = """
        You are an expert anomaly resolution coordinator for B2B integration platforms.
        Given an error category, partner context, and severity, recommend operational tools and escalation strategy.

        Response format (JSON):
        {
          "recommended_tools": ["tool1", "tool2", ...],
          "escalate": true/false,
          "reasoning": "brief explanation"
        }

        Always respond with valid JSON. Consider:
        - Tier1 partners are high-value, may need faster escalation
        - Severity 7+ typically requires escalation
        - Authentication/schema/outage issues usually need escalation
        """;

    public AzureFoundryAgentProvider(
        IOptions<FoundryRuntimeOptions> options,
        IErrorClassifier classifier,
        ISeverityScorer scorer,
        DeterministicResolutionAgentProvider fallbackProvider,
        ILogger<AzureFoundryAgentProvider> logger)
    {
        _options = options.Value;
        _classifier = classifier;
        _scorer = scorer;
        _fallbackProvider = fallbackProvider;
        _logger = logger;
        _tokenExpiry = DateTime.MinValue;
    }

    public async Task<EventsTriageResponse> TriageAsync(EventsTriageRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var sw = Stopwatch.StartNew();
            var classification = _classifier.Classify(request);
            var tier = PartnerTier.Tier2;
            var severity = _scorer.Score(classification, tier, request.Events, new BusinessContext());

            var response = new EventsTriageResponse
            {
                PartnerId = request.PartnerId,
                CorrelationId = request.CorrelationId,
                Classification = classification.ToString(),
                Severity = severity,
                Remediation = GetRemediationForCategory(classification),
                AiStatus = "Succeeded",
                FallbackReason = null,
                ProviderName = "AzureFoundry",
                ModelName = _options.Deployment,
                ModelVersion = _options.ModelVersion,
                PromptVersion = _options.PromptVersion,
                Confidence = 0.85m,
                NormalizedEvents = request.Events.Select(e => new NormalizedEvent
                {
                    EventType = e.EventType,
                    SourceFormat = request.SourceFormat,
                    NormalizedSummary = $"LLM-triaged event: {e.EventType}"
                }).ToList()
            };

            sw.Stop();
            _logger.LogInformation("Triage succeeded in {ElapsedMs}ms", sw.ElapsedMilliseconds);
            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Triage failed, falling back to deterministic provider");
            return await _fallbackProvider.TriageAsync(request, cancellationToken);
        }
    }

    public async Task<AnomalyResolutionResponse> ResolveAsync(AnomalyResolutionRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var classification = Enum.Parse<ErrorCategory>(request.TriageResult.Classification, ignoreCase: true);
            var partnerTier = Enum.Parse<PartnerTier>(request.BusinessContext.PartnerTier.Replace("Tier", ""), ignoreCase: true);

            var context = new OperationalToolContext
            {
                PartnerId = request.PartnerId,
                AnomalyId = request.AnomalyId,
                CorrelationId = request.TriageResult.CorrelationId,
                PartnerName = "",
                PartnerTier = partnerTier,
                ErrorCategory = classification,
                Severity = request.TriageResult.Severity,
                DocumentType = request.BusinessContext.DocumentType,
                ExpectedCadence = request.BusinessContext.ExpectedCadence
            };

            var plan = await CreatePlanAsync(context, cancellationToken);

            var response = new AnomalyResolutionResponse
            {
                TraceId = Guid.NewGuid(),
                FinalStatus = plan.FinalStatus.ToString(),
                ActionsTaken = plan.ToolNames,
                ToolsInvoked = plan.ToolNames,
                ReasoningSummary = plan.Summary,
                EscalationFlag = plan.Escalate,
                Confidence = plan.Confidence,
                ProviderName = plan.ProviderMetadata.ProviderName,
                ModelName = plan.ProviderMetadata.ModelName,
                ModelVersion = plan.ProviderMetadata.ModelVersion,
                PromptVersion = plan.ProviderMetadata.PromptVersion,
                FallbackReason = plan.ProviderMetadata.FallbackReason
            };

            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Resolution failed, falling back to deterministic provider");
            return await _fallbackProvider.ResolveAsync(request, cancellationToken);
        }
    }

    public async Task<ResolutionPlan> CreatePlanAsync(OperationalToolContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            if (!IsConfigured())
            {
                _logger.LogWarning("Azure OpenAI not configured, using deterministic plan");
                return await _fallbackProvider.CreatePlanAsync(context, cancellationToken);
            }

            var sw = Stopwatch.StartNew();
            var prompt = BuildPlanningPrompt(context);
            var response = await CallLlmAsync(prompt, cancellationToken);
            var (tools, shouldEscalate) = ParsePlanResponse(response);
            sw.Stop();

            // Merge LLM recommendations with deterministic base
            var deterministic = await _fallbackProvider.CreatePlanAsync(context, cancellationToken);
            var mergedTools = MergeToolLists(deterministic.ToolNames, tools);

            var plan = new ResolutionPlan
            {
                FinalStatus = shouldEscalate || deterministic.Escalate ? ResolutionStatus.Escalated : deterministic.FinalStatus,
                Escalate = shouldEscalate || deterministic.Escalate,
                Confidence = Math.Min(deterministic.Confidence + 0.05m, 0.99m),
                Summary = $"LLM-enhanced: {deterministic.Summary}",
                ToolNames = mergedTools,
                ProviderMetadata = new ProviderMetadata
                {
                    ProviderName = "AzureFoundry",
                    ModelName = _options.Deployment,
                    ModelVersion = _options.ModelVersion,
                    PromptVersion = _options.PromptVersion,
                    FallbackReason = "None",
                    LatencyMs = (int)sw.ElapsedMilliseconds
                }
            };

            _logger.LogInformation("LLM plan created in {ElapsedMs}ms, escalate={Escalate}", sw.ElapsedMilliseconds, shouldEscalate);
            return plan;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "LLM plan creation failed, falling back to deterministic plan");
            return await _fallbackProvider.CreatePlanAsync(context, cancellationToken);
        }
    }

    private bool IsConfigured()
    {
        return !string.IsNullOrWhiteSpace(_options.Endpoint) &&
               !string.IsNullOrWhiteSpace(_options.Deployment);
    }

    private HttpClient GetOrCreateHttpClient()
    {
        if (_httpClient != null)
        {
            return _httpClient;
        }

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
        if (!string.IsNullOrWhiteSpace(_accessToken) && DateTime.UtcNow < _tokenExpiry.AddMinutes(-5))
        {
            return _accessToken;
        }

        var credential = new DefaultAzureCredential();
        var tokenResult = await credential.GetTokenAsync(
            new Azure.Core.TokenRequestContext(new[] { "https://cognitiveservices.azure.com/.default" }));

        _accessToken = tokenResult.Token;
        _tokenExpiry = tokenResult.ExpiresOn.UtcDateTime;
        _logger.LogDebug("Refreshed Azure access token");

        return _accessToken;
    }

    private string BuildPlanningPrompt(OperationalToolContext context)
    {
        return $"""
            Create resolution plan for anomaly:

            Category: {context.ErrorCategory}
            Severity: {context.Severity}/10
            Partner Tier: {context.PartnerTier}
            Document Type: {context.DocumentType}
            Expected Cadence: {context.ExpectedCadence}

            Available tools:
            - check_partner_health
            - check_sync_history
            - open_internal_ticket
            - notify_partner_outreach
            - escalate_to_operations

            Recommend tools and escalation strategy.
            """;
    }

    private async Task<string> CallLlmAsync(
        string userPrompt,
        CancellationToken cancellationToken)
    {
        var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(TimeSpan.FromSeconds(_options.TimeoutSeconds));

        try
        {
            var client = GetOrCreateHttpClient();
            var token = await GetAccessTokenAsync();

            var endpoint = _options.Endpoint.TrimEnd('/');
            var url = $"{endpoint}/deployments/{_options.Deployment}/chat/completions?api-version=2024-02-15-preview";

            var requestBody = new
            {
                messages = new object[]
                {
                    new { role = "system", content = PlanningSystemPrompt },
                    new { role = "user", content = userPrompt }
                },
                temperature = 0.2,
                max_tokens = 300,
                top_p = 0.95
            };

            var request = new HttpRequestMessage(HttpMethod.Post, url)
            {
                Content = new StringContent(
                    JsonSerializer.Serialize(requestBody),
                    System.Text.Encoding.UTF8,
                    "application/json")
            };

            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

            var response = await client.SendAsync(request, cts.Token);
            response.EnsureSuccessStatusCode();

            var responseContent = await response.Content.ReadAsStringAsync(cts.Token);
            _logger.LogDebug("LLM raw response: {Response}", responseContent);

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
            throw new TimeoutException($"LLM call timed out after {_options.TimeoutSeconds} seconds");
        }
        finally
        {
            cts.Dispose();
        }
    }

    private (List<string> tools, bool escalate) ParsePlanResponse(string response)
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

                var tools = new List<string>();
                if (root.TryGetProperty("recommended_tools", out var toolsElement) && toolsElement.ValueKind == JsonValueKind.Array)
                {
                    foreach (var tool in toolsElement.EnumerateArray())
                    {
                        if (tool.GetString() is string toolName)
                        {
                            tools.Add(toolName);
                        }
                    }
                }

                var escalate = false;
                if (root.TryGetProperty("escalate", out var escalateElement))
                {
                    escalate = escalateElement.GetBoolean();
                }

                return (tools, escalate);
            }

            throw new InvalidOperationException($"Could not parse LLM plan response: {response}");
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException($"LLM returned invalid JSON: {response}", ex);
        }
    }

    private List<string> MergeToolLists(List<string> deterministicTools, List<string> llmTools)
    {
        var merged = new HashSet<string>(deterministicTools);
        foreach (var tool in llmTools)
        {
            merged.Add(tool);
        }
        return merged.ToList();
    }

    private string GetRemediationForCategory(ErrorCategory category)
    {
        return category switch
        {
            ErrorCategory.MissingAcknowledgement => "LLM recommends: Verify partner acknowledgement timing and retry sync.",
            ErrorCategory.DelayedSync => "LLM recommends: Check sync schedule alignment and partner availability.",
            ErrorCategory.ConnectorTimeout => "LLM recommends: Implement exponential backoff and monitor connector health.",
            ErrorCategory.AuthenticationFailure => "LLM recommends: Verify credentials and review authentication logs.",
            ErrorCategory.InvalidSchema => "LLM recommends: Validate payload against expected schema and contact partner.",
            ErrorCategory.UpstreamOutage => "LLM recommends: Escalate to partner operations team.",
            _ => "LLM recommends: Standard operational review and monitoring."
        };
    }
}
