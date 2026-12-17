namespace LouisAgent.Core.Mcp.Tests.Servers;

/// <summary>
/// One request that reached a made-up server: its HTTP verb, and what it asked for over MCP, as <c>tools/list</c>,
/// when it was a message.
/// </summary>
internal sealed record ServerRequest(string Verb, string? Asks);
