using System.Text.Json;

namespace TrueCommerce.Api.Tests.Infrastructure;

public static class HttpContentExtensions
{
    public static async Task<T?> ReadAsAsync<T>(this HttpContent content) where T : class
    {
        var json = await content.ReadAsStringAsync();
        return JsonSerializer.Deserialize<T>(json);
    }
}
