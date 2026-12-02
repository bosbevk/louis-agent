namespace LouisAgent.Core.Messages.Holes.Drafts;

/// <summary>
/// A draft waiting: its name, its short hash, what it does, and the call it was proved with and its answer.
/// </summary>
public sealed record DraftListedHoles(string Name, string Hash, string Description, string Example);
