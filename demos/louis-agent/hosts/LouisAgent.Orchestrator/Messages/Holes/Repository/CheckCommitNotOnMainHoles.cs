namespace LouisAgent.Orchestrator.Messages.Holes.Repository;

/// <summary>The main branch the fix's commit must not be on yet.</summary>
public sealed record CheckCommitNotOnMainHoles(string Branch);
