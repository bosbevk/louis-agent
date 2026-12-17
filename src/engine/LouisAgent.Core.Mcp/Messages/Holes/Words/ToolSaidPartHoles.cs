namespace LouisAgent.Core.Mcp.Messages.Holes.Words;

/// <summary>One part of a long text a server says of a tool: whose, which text, and which part of how many.</summary>
public sealed record ToolSaidPartHoles(string Server, string Tool, string Text, int Part, int Parts, string Words);
