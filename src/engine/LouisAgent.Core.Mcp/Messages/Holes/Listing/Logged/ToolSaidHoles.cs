namespace LouisAgent.Core.Mcp.Messages.Holes.Listing.Logged;

/// <summary>
/// The four hints a server gives of one tool, each as our own yes, no or not given. None of the server's texts is here.
/// </summary>
public sealed record ToolSaidHoles(
    string Server,
    string Tool,
    string ReadOnly,
    string Destructive,
    string Idempotent,
    string OpenWorld);
