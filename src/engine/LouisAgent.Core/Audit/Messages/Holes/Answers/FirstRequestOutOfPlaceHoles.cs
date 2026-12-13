namespace LouisAgent.Core.Audit.Messages.Holes.Answers;

/// <summary>The model's call whose decision line names a first request where it shouldn't, or doesn't.</summary>
public sealed record FirstRequestOutOfPlaceHoles(string? Call);
