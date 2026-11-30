namespace LouisAgent.Packs.Git.Messages.Holes;

/// <summary>The parameter given a refspec where a branch name belongs, and the refspec.</summary>
public sealed record GitRefspecRefusedHoles(string Parameter, string Value);
