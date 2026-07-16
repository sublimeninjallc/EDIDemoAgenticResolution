using System.Text.Json;

namespace TrueCommerce.Api.Application.Tools;

public sealed class CheckPartnerHealthTool : IOperationalTool
{
    private readonly IHttpClientFactory _httpClientFactory;

    public string Name => "check_partner_health";

    public CheckPartnerHealthTool(IHttpClientFactory httpClientFactory)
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
                context.PartnerId,
                context.PartnerName,
                // The endpoint contract expects the tier name, not the enum's numeric value
                PartnerTier = context.PartnerTier.ToString()
            };

            var content = new StringContent(
                JsonSerializer.Serialize(request),
                System.Text.Encoding.UTF8,
                "application/json");

            var response = await client.PostAsync("tools/check-partner-health", content, cancellationToken);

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
