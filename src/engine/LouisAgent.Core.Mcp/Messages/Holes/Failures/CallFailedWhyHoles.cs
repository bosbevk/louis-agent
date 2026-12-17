namespace LouisAgent.Core.Mcp.Messages.Holes.Failures;

/// <summary>The tool whose call failed, and why in .NET's words, which may hold the server's address.</summary>
public sealed record CallFailedWhyHoles(string Tool, string Why);
