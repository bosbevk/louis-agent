namespace LouisAgent.Api.Evals.Messages.Holes;

/// <summary>The setting that names the judge's profile, the name it gave, and the profiles the host lists.</summary>
public sealed record JudgeProfileUnknownHoles(string Setting, string Name, string Available);
