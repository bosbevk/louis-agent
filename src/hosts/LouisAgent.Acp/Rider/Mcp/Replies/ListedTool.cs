using System.Text.Json;

namespace LouisAgent.Acp.Rider.Mcp.Replies;

/// <summary>One tool as Rider lists it: its name, what it does, and the arguments it takes.</summary>
public sealed record ListedTool(string? Name, string? Description, JsonElement InputSchema)
{
    /// <summary>The tool as the discovery registers it; one without a name or a description is skipped.</summary>
    public DiscoveredTool? ToDiscovered() =>
        Name is null || Description is null ? null : new DiscoveredTool(Name, Description, InputSchema);
}
