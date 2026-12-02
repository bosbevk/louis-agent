using System.Text.Json;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Acp.Messages;
using LouisAgent.Acp.Messages.Holes.UserText;

namespace LouisAgent.Acp.Protocol.Envelopes;

/// <summary>What a line Rider sends must hold to be a request the server answers, read from its JSON.</summary>
internal static class IncomingRequests
{
    /// <summary>
    /// Whether a line's JSON can be a request: an object with a method that is a string, as JSON-RPC 2.0 requires.
    /// Anything else is its Invalid Request.
    /// </summary>
    public static bool IsARequest(JsonElement root) =>
        root.ValueKind == JsonValueKind.Object &&
        root.TryGetProperty("method", out JsonElement method) &&
        method.ValueKind == JsonValueKind.String;

    /// <summary>A text property the request must carry; without it the request fails with what was missing.</summary>
    public static string RequiredString(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out JsonElement property) ||
            string.IsNullOrWhiteSpace(property.GetString()))
        {
            var missing = new MissingPropertyHoles(propertyName);
            throw new InvalidOperationException(MessageText.Format(AcpUserText.MissingProperty, missing));
        }

        return property.GetString()!;
    }
}
