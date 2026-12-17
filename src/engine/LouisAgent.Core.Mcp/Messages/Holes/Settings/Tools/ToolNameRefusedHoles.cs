namespace LouisAgent.Core.Mcp.Messages.Holes.Settings.Tools;

/// <summary>The key of the entry, the tool name it makes, and the most characters a name may have.</summary>
public sealed record ToolNameRefusedHoles(string Key, string Name, int Longest);
