namespace LouisAgent.Packs.DotNet.Messages.Holes;

/// <summary>The last of what a test run printed before it ran out of time.</summary>
public sealed record TestRunTimedOutHoles(string Output);
