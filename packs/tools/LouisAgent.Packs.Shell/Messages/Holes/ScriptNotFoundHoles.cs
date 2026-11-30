namespace LouisAgent.Packs.Shell.Messages.Holes;

/// <summary>The script path asked for that isn't in the workspace.</summary>
public sealed record ScriptNotFoundHoles(string Path);
