namespace LouisAgent.Orchestrator.Messages.Holes.State;

/// <summary>The state folder the runner may write, and the runner's account.</summary>
public sealed record StateFolderWritableHoles(string Folder, string Runner);
