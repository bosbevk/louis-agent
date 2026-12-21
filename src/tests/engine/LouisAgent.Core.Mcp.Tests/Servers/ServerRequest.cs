namespace LouisAgent.Core.Mcp.Tests.Servers;

/// <summary>
/// One request that reached a made-up server: its HTTP verb, what it asked for over MCP, as <c>tools/list</c>, when it
/// was a message, and the Authorization header it came with, if any.
/// </summary>
internal sealed record ServerRequest(string Verb, string? Asks, string? Authorization);
