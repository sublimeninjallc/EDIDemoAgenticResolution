# Azure AI Foundry Configuration

## Endpoint Details (from Technical Interview)

```
Endpoint: https://AgenticEnvironment.services.ai.azure.com/openai/v1
Deployment: gpt54mini
Auth: DefaultAzureCredential (Managed Identity)
Token Provider: https://ai.azure.com/.default
```

## SDK Integration

For C#, we'll use:
- `Azure.AI.OpenAI` NuGet package
- `Azure.Identity` for credential management

## Implementation Strategy

1. Create AzureFoundryAgentProvider
2. Configure endpoint in appsettings.json
3. Implement token provider for managed identity
4. Add request/response handling for tool calling
5. Implement error handling and fallback

## Error Handling

- Timeout: 30s per request
- Rate limit: Respect Retry-After headers
- Fallback: Use DeterministicProvider if Azure unavailable
- Logging: All interactions for audit trail
