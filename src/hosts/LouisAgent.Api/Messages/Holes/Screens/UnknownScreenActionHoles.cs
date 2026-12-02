namespace LouisAgent.Api.Messages.Holes.Screens;

/// <summary>An action a screen doesn't offer: the screen, and the action asked for.</summary>
public sealed record UnknownScreenActionHoles(string Name, string Action);
