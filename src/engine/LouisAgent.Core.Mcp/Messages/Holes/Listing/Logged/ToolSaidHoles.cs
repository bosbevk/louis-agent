namespace LouisAgent.Core.Mcp.Messages.Holes.Listing.Logged;

/// <summary>
/// All that a server says of one tool and that its hash covers, each on one line. The second title is the one among
/// the tool's hints, where MCP has a place for it too.
/// </summary>
public sealed record ToolSaidHoles(
    string Server,
    string Tool,
    string Title,
    string SecondTitle,
    string ReadOnly,
    string Destructive,
    string Idempotent,
    string OpenWorld,
    string InputSchema,
    string OutputSchema,
    string Description);
