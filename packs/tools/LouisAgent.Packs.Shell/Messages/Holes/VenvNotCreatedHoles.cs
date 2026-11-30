namespace LouisAgent.Packs.Shell.Messages.Holes;

/// <summary>Where the virtual environment should have been made, and the last of what Python said.</summary>
public sealed record VenvNotCreatedHoles(string Directory, string Output);
