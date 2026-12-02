namespace LouisAgent.Api.Messages.Holes.Screens;

/// <summary>A row a screen doesn't have: the screen, and the row asked for.</summary>
public sealed record UnknownScreenRowHoles(string Name, string Row);
