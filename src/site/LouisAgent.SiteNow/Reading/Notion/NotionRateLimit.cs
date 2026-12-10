using System.Text.Json;

namespace LouisAgent.SiteNow.Reading.Notion;

/// <summary>Recognizes Notion throttling that cannot be retried by this client.</summary>
internal static class NotionRateLimit
{
    /// <summary>Returns true when Notion says the connection itself is blocked.</summary>
    public static async Task<bool> IsConnectionBlockedAsync(HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        try
        {
            using var document = await JsonDocument.ParseAsync(
                await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
            return document.RootElement.TryGetProperty("additional_data", out var details) &&
                   details.TryGetProperty("rate_limit_reason", out var reason) &&
                   reason.ValueKind == JsonValueKind.String &&
                   reason.GetString() == "public_api_request_blocked";
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
