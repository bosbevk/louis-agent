namespace LouisAgent.Packs.DotNet.Messages.Holes;

/// <summary>The build's summary, when it failed before any test ran.</summary>
public sealed record BuildFailedBeforeTestsHoles(string Build);
