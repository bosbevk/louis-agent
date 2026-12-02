namespace LouisAgent.Core.Prompting.Headers.Agent.Library;

/// <summary>A draft waiting for a person's decision: what it does, and the hash of the version that does it.</summary>
public sealed record WaitingDraft(string Description, string Hash);
