namespace LouisAgent.Evals.Messages.Holes.Judging.Turns;

/// <summary>The page the person was on when they asked: its address, its title and its words.</summary>
public sealed record PageShownHoles(string Url, string Title, string Text);
