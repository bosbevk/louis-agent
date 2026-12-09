using System.Text.Json;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Agent.Tools.Parameters;

/// <summary>
/// The argument names a tool declares, in its schema's order. A name the model sends beyond them is its own words, so
/// the log line and the audit record never write one.
/// </summary>
internal static class DeclaredParameters
{
    /// <summary>The names the tool's schema declares, in its order; the binder matches them exactly.</summary>
    public static IReadOnlyList<string> Of(AIFunction tool)
    {
        if (tool.JsonSchema.ValueKind != JsonValueKind.Object
            || !tool.JsonSchema.TryGetProperty("properties", out var properties)
            || properties.ValueKind != JsonValueKind.Object)
            return [];
        return [.. properties.EnumerateObject().Select(property => property.Name)];
    }
}
