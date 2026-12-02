namespace LouisAgent.Mcp.Messages.Holes;

/// <summary>A transport that names nothing: the value given, and the ones it may be.</summary>
public sealed record UnknownMcpTransportHoles(string? Value, string Supported);
