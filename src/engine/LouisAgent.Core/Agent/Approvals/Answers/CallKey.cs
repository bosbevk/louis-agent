using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Agent.Approvals.Answers;

/// <summary>
/// What makes two calls the same call: the tool, and its arguments written with every object's keys in order, so a
/// model that lists them in another order still makes the same call, and any other value makes another.
/// </summary>
/// <param name="Tool">The tool the call is to.</param>
/// <param name="Arguments">Its arguments as JSON, keys in order.</param>
internal sealed record CallKey(string Tool, string Arguments)
{
    /// <summary>The call's key.</summary>
    public static CallKey Of(FunctionCallContent call)
    {
        var written = JsonSerializer.SerializeToNode(call.Arguments ?? new Dictionary<string, object?>(),
            AIJsonUtilities.DefaultOptions);
        return new CallKey(call.Name, InOrder(written)?.ToJsonString() ?? "null");
    }

    /// <summary>The value with every object's keys in order, each value in order too.</summary>
    private static JsonNode? InOrder(JsonNode? node) => node switch
    {
        JsonObject json => new JsonObject(json.OrderBy(property => property.Key, StringComparer.Ordinal)
            .Select(property => KeyValuePair.Create(property.Key, InOrder(property.Value)))),
        JsonArray list => new JsonArray([.. list.Select(InOrder)]),
        _ => node?.DeepClone()
    };
}
