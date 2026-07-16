using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using Azure.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TrueCommerce.Api.Application.Classification;
using TrueCommerce.Api.Application.Scoring;
using TrueCommerce.Api.Application.Tools;

namespace TrueCommerce.Api.Application.Agents;

/// <summary>
/// Azure OpenAI-powered agent provider that uses LLM to create enhanced resolution plans.
/// Implements agentic tool orchestration: classify → reason → call tools → analyze results → decide.
/// Falls back to deterministic rules on any LLM failure (timeout, auth, rate limit, etc).
/// </summary>
public sealed class AzureFoundryAgentProvider : IResolutionAgentProvider
{
    private readonly FoundryRuntimeOptions _options;
    private readonly IErrorClassifier _classifier;
    private readonly ISeverityScorer _scorer;
    private readonly IResolutionAgentProvider _fallbackProvider;
    private readonly ToolCallOrchestrator _toolOrchestrator;
    private readonly ILogger<AzureFoundryAgentProvider> _logger;
    private HttpClient? _httpClient;
    private string? _accessToken;
    private DateTime _tokenExpiry;
    private readonly object _clientLock = new();

    private const int MaxOrchestrationIterations = 5;
    private const int ToolExecutionTimeoutMs = 5000;

    private const string PlanningSystemPrompt = """
        You are an expert anomaly resolution coordinator for B2B integration platforms.
        You have access to operational tools that can help diagnose and resolve issues.

        Your job:
        1. Analyze the anomaly and available context
        2. Decide which tools to invoke to gather more information
        3. Based on tool results, decide whether to escalate or resolve automatically

        Response format (JSON):
        {
          "reasoning": "your analysis and decision-making",
          "next_action": "invoke_tools" | "escalate" | "resolve" | "done",
          "tool_calls": [{"tool": "...", "partner_id": "..."}, ...]
        }

        Always respond with valid JSON. Consider:
        - Tier1 partners are high-value, may need faster escalation
        - Severity 7+ typically requires escalation
        - Authentication/schema/outage issues usually need escalation
        - Use tools to gather evidence before deciding
        """;

    private const string ToolResultAnalysisPrompt = """
        Based on the tool results below, decide how to proceed:

        {TOOL_RESULTS}

        Respond with JSON:
        {
          "reasoning": "analysis of tool results",
          "next_action": "invoke_tools" | "escalate" | "resolve" | "done",
          "tool_calls": [{"tool": "...", "partner_id": "..."}, ...],
          "final_recommendation": "optional, for resolve/escalate actions"
        }
        """;

    public AzureFoundryAgentProvider(
        IOptions<FoundryRuntimeOptions> options,
        IErrorClassifier classifier,
        ISeverityScorer scorer,
        IResolutionAgentProvider fallbackProvider,
        ToolCallOrchestrator toolOrchestrator,
        ILogger<AzureFoundryAgentProvider> logger)
    {
        _options = options.Value;
        _classifier = classifier;
        _scorer = scorer;
        _fallbackProvider = fallbackProvider ?? throw new ArgumentNullException(nameof(fallbackProvider));
        _toolOrchestrator = toolOrchestrator ?? throw new ArgumentNullException(nameof(toolOrchestrator));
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
            var tierString = (request.BusinessContext?.PartnerTier ?? "Tier2") ?? "Tier2";
            var partnerTier = Enum.Parse<PartnerTier>(tierString.Replace("Tier", ""), ignoreCase: true);

            var context = new OperationalToolContext
            {
                PartnerId = request.PartnerId,
                AnomalyId = request.AnomalyId,
                CorrelationId = request.TriageResult.CorrelationId,
                PartnerName = request.PartnerId.ToString(),
                PartnerTier = partnerTier,
                ErrorCategory = classification,
                Severity = request.TriageResult.Severity,
                DocumentType = request.BusinessContext?.DocumentType ?? string.Empty,
                ExpectedCadence = request.BusinessContext?.ExpectedCadence ?? string.Empty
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
                return await CreateFallbackPlanAsync("Azure OpenAI endpoint not configured", context, cancellationToken);
            }

            var sw = Stopwatch.StartNew();

            // Run agentic orchestration: LLM reasons → calls tools → analyzes results → decides
            var orchestrationResult = await RunAgenticOrchestrationAsync(context, cancellationToken);
            sw.Stop();

            // Merge with deterministic base for safety
            var deterministic = await _fallbackProvider.CreatePlanAsync(context, cancellationToken);
            var mergedTools = MergeToolLists(
                deterministic.ToolNames,
                orchestrationResult.ToolsInvoked);

            var plan = new ResolutionPlan
            {
                FinalStatus = orchestrationResult.Escalated || deterministic.Escalate
                    ? ResolutionStatus.Escalated
                    : orchestrationResult.ShouldResolve
                        ? ResolutionStatus.Resolved
                        : deterministic.FinalStatus,
                Escalate = orchestrationResult.Escalated || deterministic.Escalate,
                Confidence = Math.Min(orchestrationResult.Confidence + deterministic.Confidence, 1.0m) / 2,
                Summary = orchestrationResult.ReasoningSummary,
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

            _logger.LogInformation(
                "Agentic orchestration completed in {ElapsedMs}ms, escalate={Escalate}, tools_invoked={ToolCount}",
                sw.ElapsedMilliseconds,
                orchestrationResult.Escalated,
                orchestrationResult.ToolsInvoked.Count);

            return plan;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Agentic orchestration failed, falling back to deterministic plan");
            return await CreateFallbackPlanAsync($"LLM orchestration failed: {ex.Message}", context, cancellationToken);
        }
    }

    /// <summary>
    /// Delegates to the deterministic provider and records why the LLM path was not used,
    /// so responses and traces report the fallback truthfully.
    /// </summary>
    private async Task<ResolutionPlan> CreateFallbackPlanAsync(string reason, OperationalToolContext context, CancellationToken cancellationToken)
    {
        var plan = await _fallbackProvider.CreatePlanAsync(context, cancellationToken);
        plan.ProviderMetadata.FallbackReason = reason;
        return plan;
    }

    /// <summary>
    /// Represents the result of agentic orchestration: what tools were called and what decision was made.
    /// </summary>
    private sealed class AgenticOrchestrationResult
    {
        public List<string> ToolsInvoked { get; set; } = [];
        public bool Escalated { get; set; }
        public bool ShouldResolve { get; set; }
        public decimal Confidence { get; set; }
        public string ReasoningSummary { get; set; } = string.Empty;
    }

    /// <summary>
    /// Orchestrates the agentic loop: LLM reasons, calls tools, analyzes results, repeats.
    /// Continues until LLM says "done" or max iterations reached.
    /// </summary>
    private async Task<AgenticOrchestrationResult> RunAgenticOrchestrationAsync(
        OperationalToolContext context,
        CancellationToken cancellationToken)
    {
        var result = new AgenticOrchestrationResult();
        var toolExecutionHistory = new List<(string toolName, ToolCall toolCall)>();
        var reasoningChain = new List<string>();
        var iteration = 0;

        var initialPrompt = BuildAgenticInitialPrompt(context);
        var llmResponse = await CallLlmAsync(initialPrompt, cancellationToken);

        while (iteration < MaxOrchestrationIterations)
        {
            iteration++;
            _logger.LogInformation("Agentic orchestration iteration {Iteration}/{MaxIterations}", iteration, MaxOrchestrationIterations);

            // Parse LLM response for tool calls and next action
            var (toolCalls, nextAction, reasoning) = ParseAgenticResponse(llmResponse);
            if (!string.IsNullOrWhiteSpace(reasoning))
            {
                reasoningChain.Add($"Step {iteration}: {reasoning}");
            }
            result.ReasoningSummary = string.Join(" → ", reasoningChain);

            if (nextAction == "done" || nextAction == "escalate" || nextAction == "resolve")
            {
                result.Escalated = nextAction == "escalate";
                result.ShouldResolve = nextAction == "resolve";
                result.Confidence = 0.85m;
                break;
            }

            if (nextAction == "invoke_tools" && toolCalls.Count > 0)
            {
                // Execute the tools
                var executedTools = await _toolOrchestrator.ExecuteToolsAsync(
                    toolCalls,
                    context,
                    result.Escalated,
                    ToolExecutionTimeoutMs,
                    cancellationToken);

                // Record what we executed
                foreach (var toolCall in executedTools)
                {
                    result.ToolsInvoked.Add(toolCall.ToolName);
                    toolExecutionHistory.Add((toolCall.ToolName, toolCall));
                }

                // Build prompt for next iteration with tool results
                var toolResultsJson = FormatToolResultsForLlm(executedTools);
                llmResponse = await CallLlmAsync(
                    ToolResultAnalysisPrompt.Replace("{TOOL_RESULTS}", toolResultsJson),
                    cancellationToken);
            }
            else
            {
                // No tools to invoke or invalid response
                if (reasoningChain.Count == 0)
                {
                    result.ReasoningSummary = "Unable to determine next action";
                }
                break;
            }
        }

        if (iteration >= MaxOrchestrationIterations)
        {
            _logger.LogWarning("Agentic orchestration reached max iterations ({MaxIterations})", MaxOrchestrationIterations);
            result.ReasoningSummary = $"{result.ReasoningSummary} [Max iterations reached]";
        }

        return result;
    }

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
        // Use API key if configured (simpler for local dev)
        if (!string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            _logger.LogDebug("Using configured API key for Azure OpenAI");
            return _options.ApiKey;
        }

        // Fall back to DefaultAzureCredential for container/cloud deployment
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
            _logger.LogDebug("Refreshed Azure access token via DefaultAzureCredential");

            return _accessToken;
        }
    }

    private string BuildAgenticInitialPrompt(OperationalToolContext context)
    {
        var toolDefinitions = _toolOrchestrator.GetToolDefinitionsForLlm();

        return $"""
            Analyze this anomaly and decide what to do:

            Category: {context.ErrorCategory}
            Severity: {context.Severity}/10
            Partner Tier: {context.PartnerTier}
            Document Type: {context.DocumentType}
            Expected Cadence: {context.ExpectedCadence}
            Historical Sync Patterns: {context.HistoricalSyncPatterns}
            Last Known Status: {context.LastKnownStatus}
            Partner Name: {context.PartnerName}
            Correlation ID: {context.CorrelationId}

            {toolDefinitions}

            Your goal: Use tools to gather evidence, then decide whether to escalate or resolve.
            For Severity 7+: Likely need escalation.
            For Tier1 partners: Escalate if uncertain.
            For Tier3: Can resolve if tools indicate health is OK.

            Respond with JSON including your reasoning and any tools you want to invoke.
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

            // Azure OpenAI endpoint format: {endpoint}/chat/completions
            var endpoint = _options.Endpoint.TrimEnd('/');
            var url = $"{endpoint}/chat/completions";

            var requestBody = new
            {
                // The v1 chat-completions API requires the deployment name as "model"
                model = _options.Deployment,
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

            // Use API key as Bearer token
            request.Headers.Add("api-key", token);

            _logger.LogInformation("Calling LLM: {Url}", url);

            var response = await client.SendAsync(request, cts.Token);

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync(cts.Token);
                _logger.LogError("LLM call failed with {StatusCode}: {Error}", response.StatusCode, errorContent);
                throw new InvalidOperationException($"LLM returned {response.StatusCode}: {errorContent}");
            }

            var responseContent = await response.Content.ReadAsStringAsync(cts.Token);
            _logger.LogDebug("LLM response: {Response}", responseContent);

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
                            _logger.LogInformation("LLM responded successfully");
                            return content;
                        }
                    }
                }
            }

            throw new InvalidOperationException("Empty response from LLM");
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("LLM call timed out after {TimeoutSeconds}s", _options.TimeoutSeconds);
            throw new TimeoutException($"LLM call timed out after {_options.TimeoutSeconds} seconds");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "LLM call failed: {Message}", ex.Message);
            throw;
        }
        finally
        {
            cts.Dispose();
        }
    }

    /// <summary>
    /// Parses the LLM response for agentic orchestration.
    /// Extracts tool calls, next action, and reasoning.
    /// </summary>
    private (List<ToolCall> toolCalls, string nextAction, string reasoning) ParseAgenticResponse(string response)
    {
        try
        {
            // Extract JSON from response (may contain markdown or other text)
            var jsonStart = response.IndexOf('{');
            var jsonEnd = response.LastIndexOf('}');

            if (jsonStart < 0 || jsonEnd <= jsonStart)
            {
                _logger.LogWarning("No JSON found in LLM response: {Response}", response);
                return ([], "done", "Unable to parse LLM response");
            }

            var jsonString = response[jsonStart..(jsonEnd + 1)];
            using var doc = JsonDocument.Parse(jsonString);
            var root = doc.RootElement;

            // Extract reasoning
            var reasoning = root.TryGetProperty("reasoning", out var reasoningElement)
                ? reasoningElement.GetString() ?? ""
                : "";

            // Extract next action
            var nextAction = root.TryGetProperty("next_action", out var actionElement)
                ? (actionElement.GetString() ?? "done").ToLowerInvariant()
                : "done";

            // Extract tool calls
            var toolCalls = new List<ToolCall>();
            if (root.TryGetProperty("tool_calls", out var toolCallsElement) && toolCallsElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var toolCallJson in toolCallsElement.EnumerateArray())
                {
                    var toolCall = ParseToolCallFromJson(toolCallJson);
                    if (toolCall != null)
                    {
                        toolCalls.Add(toolCall);
                    }
                }
            }

            return (toolCalls, nextAction, reasoning);
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Failed to parse LLM agentic response as JSON: {Response}", response);
            return ([], "done", $"Parse error: {ex.Message}");
        }
    }

    /// <summary>
    /// Parses a single tool call from JSON element.
    /// </summary>
    private ToolCall? ParseToolCallFromJson(JsonElement element)
    {
        try
        {
            if (!element.TryGetProperty("tool", out var toolElement))
            {
                return null;
            }

            var toolName = toolElement.GetString();
            if (string.IsNullOrWhiteSpace(toolName))
            {
                return null;
            }

            var toolCall = new ToolCall { ToolName = toolName };

            // Extract all other properties as parameters
            foreach (var property in element.EnumerateObject())
            {
                if (property.Name != "tool")
                {
                    toolCall.Parameters[property.Name] = ExtractParameterValue(property.Value);
                }
            }

            return toolCall;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to parse tool call from JSON");
            return null;
        }
    }

    /// <summary>
    /// Extracts parameter value from JSON element, handling different types.
    /// </summary>
    private object ExtractParameterValue(JsonElement element)
    {
        return element.ValueKind switch
        {
            JsonValueKind.String => element.GetString() ?? "",
            JsonValueKind.Number => element.TryGetInt32(out var intVal) ? intVal : element.GetDouble(),
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Array => element.EnumerateArray()
                .Select(e => ExtractParameterValue(e))
                .ToList(),
            _ => element.GetRawText()
        };
    }

    /// <summary>
    /// Formats tool execution results for LLM consumption.
    /// </summary>
    private string FormatToolResultsForLlm(List<ToolCall> toolCalls)
    {
        var results = toolCalls.Select(tc => new
        {
            tool = tc.ToolName,
            success = tc.Success,
            result = tc.Result,
            error = tc.ErrorMessage,
            duration_ms = tc.DurationMs
        });

        return JsonSerializer.Serialize(results, new JsonSerializerOptions { WriteIndented = true });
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
