namespace LouisAgent.Core.Hosting.Messages.Holes;

/// <summary>The toolset profile dropped from the cache, and how many profiles the cache keeps.</summary>
public sealed record ToolsetProfileDroppedHoles(string Toolsets, int Capacity);
