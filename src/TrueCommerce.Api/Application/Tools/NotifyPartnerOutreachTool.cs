using System.Text.Json;

namespace TrueCommerce.Api.Application.Tools;

public sealed class NotifyPartnerOutreachTool : IOperationalTool
{
    private readonly IHttpClientFactory _httpClientFactory;

    public string Name => "notify_partner_outreach";

    public NotifyPartnerOutreachTool(IHttpClientFactory httpClientFactory)
    {
        _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
    }

    public async Task<OperationalToolResult> ExecuteAsync(OperationalToolContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            var client = _httpClientFactory.CreateClient("TrueCommerceApi");

            var request = new
            {
                context.PartnerName,
                IssueSummary = $"Anomaly {context.ErrorCategory} (Severity {context.Severity})",
                ContactEmail = string.Empty
            };

            var content = new StringContent(
                JsonSerializer.Serialize(request),
                System.Text.Encoding.UTF8,
                "application/json");

            var response = await client.PostAsync("tools/notify-partner-outreach", content, cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                var responseText = await response.Content.ReadAsStringAsync(cancellationToken);
                var result = JsonSerializer.Deserialize<JsonElement>(responseText);

                // Validate that result is an object before accessing properties
                if (result.ValueKind != JsonValueKind.Object)
                {
                    return new OperationalToolResult
                    {
                        ToolName = Name,
                        Status = ToolStatus.Failed,
                        Summary = "Invalid response format from tool endpoint",
                        CompletedAtUtc = DateTimeOffset.UtcNow
                    };
                }

                var status = (result.TryGetProperty("status", out var statusElement) && statusElement.ValueKind == JsonValueKind.String
                    ? statusElement.GetString()
                    : null) switch
                {
                    "escalate" => ToolStatus.Failed,
                    _ => ToolStatus.Succeeded
                };

                var message = (result.TryGetProperty("message", out var messageElement) && messageElement.ValueKind == JsonValueKind.String
                    ? messageElement.GetString()
                    : null) ?? "Tool executed";

                return new OperationalToolResult
                {
                    ToolName = Name,
                    Status = status,
                    Summary = message,
                    CompletedAtUtc = DateTimeOffset.UtcNow
                };
            }

            return new OperationalToolResult
            {
                ToolName = Name,
                Status = ToolStatus.Failed,
                Summary = $"Tool endpoint returned {response.StatusCode}",
                CompletedAtUtc = DateTimeOffset.UtcNow
            };
        }
        catch (Exception ex)
        {
            return new OperationalToolResult
            {
                ToolName = Name,
                Status = ToolStatus.Failed,
                Summary = $"Tool error: {ex.Message}",
                CompletedAtUtc = DateTimeOffset.UtcNow
            };
        }
    }
}
