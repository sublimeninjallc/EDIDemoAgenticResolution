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
                context.PartnerTier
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

                var status = result.GetProperty("status").GetString() switch
                {
                    "escalate" => ToolStatus.Failed,
                    _ => ToolStatus.Succeeded
                };

                var message = result.GetProperty("message").GetString() ?? "Tool executed";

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
