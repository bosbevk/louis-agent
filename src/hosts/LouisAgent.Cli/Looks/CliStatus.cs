namespace LouisAgent.Cli.Looks;

/// <summary>
/// One row of the table a chat opens with: a part of your program and how it is doing. The word says it, and the level
/// only colours the word, so nobody has to see the colour to know.
/// </summary>
/// <param name="Name">The part, such as <c>Camera</c>.</param>
/// <param name="Word">How it is doing, such as <c>ok</c>.</param>
public sealed record CliStatus(string Name, string Word)
{
    /// <summary>Whether that is good or bad. Left out, the word has no colour.</summary>
    public CliStatusLevel Level { get; init; } = CliStatusLevel.Neutral;

    /// <summary>What more there is to say about it, after the word.</summary>
    public string? Note { get; init; }
}
