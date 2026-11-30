using System.Text.Json;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Hosting.Engines;

/// <summary>
/// One tool as the model reads it in every request's prefix: its name, what it does and its arguments' schema, written
/// out only to estimate the prefix's size.
/// </summary>
public sealed record PrefixTool(string Name, string Description, JsonElement JsonSchema)
{
    /// <summary>The prefix's view of a tool's function.</summary>
    public static PrefixTool Of(AIFunction tool) => new(tool.Name, tool.Description, tool.JsonSchema);
}
