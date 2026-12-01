namespace LouisAgent.Packs.Triage.Messages.Holes.Runs;

/// <summary>An id refused as a run's: the id given, and the most characters an id may have.</summary>
public sealed record BadRunIdHoles(string RunId, int Most);
