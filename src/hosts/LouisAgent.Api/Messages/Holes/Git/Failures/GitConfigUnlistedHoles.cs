namespace LouisAgent.Api.Messages.Holes.Git.Failures;

/// <summary>A read that didn't run because git couldn't list its driver programs: what git said.</summary>
public sealed record GitConfigUnlistedHoles(string Output);
