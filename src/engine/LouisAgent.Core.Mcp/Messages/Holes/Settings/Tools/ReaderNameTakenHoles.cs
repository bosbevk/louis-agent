namespace LouisAgent.Core.Mcp.Messages.Holes.Settings.Tools;

/// <summary>The key of the entry that names a tool, the tool, and the name the link reader of that server takes.</summary>
public sealed record ReaderNameTakenHoles(string Key, string Tool, string Reader);
