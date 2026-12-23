namespace LouisAgent.Cli.Looks;

/// <summary>How a part of your program is doing. A terminal with colour shows its word in the colour for it.</summary>
public enum CliStatusLevel
{
    /// <summary>Neither good nor bad, so its word has no colour.</summary>
    Neutral,

    /// <summary>It works.</summary>
    Good,

    /// <summary>It works, with something to look at first.</summary>
    Warning,

    /// <summary>It doesn't work.</summary>
    Bad
}
