namespace LouisAgent.Core.Pricing.Messages.Holes;

/// <summary>A culture that names no region: the setting it came from, and its name.</summary>
public sealed record CultureHasNoRegionHoles(string Setting, string Name);
