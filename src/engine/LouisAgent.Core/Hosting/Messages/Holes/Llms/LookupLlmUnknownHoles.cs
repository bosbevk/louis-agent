namespace LouisAgent.Core.Hosting.Messages.Holes.Llms;

/// <summary>A model a lookup agent is given that is no profile, the agent, and the profiles there are.</summary>
public sealed record LookupLlmUnknownHoles(string Name, string Role, string Available);
