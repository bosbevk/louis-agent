namespace LouisAgent.Orchestrator.Messages.Holes.Startup;

/// <summary>The service with no runbooks, and the folder they were looked for in.</summary>
public sealed record NoRunbooksHoles(string Service, string Directory);
