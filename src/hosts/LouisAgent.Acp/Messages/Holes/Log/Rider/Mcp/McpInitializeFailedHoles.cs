using System.Net;

namespace LouisAgent.Acp.Messages.Holes.Log.Rider.Mcp;

/// <summary>The status Rider answered the opening call with, and what it said.</summary>
public sealed record McpInitializeFailedHoles(HttpStatusCode Status, string Body);
