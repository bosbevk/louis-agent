namespace LouisAgent.Cli.Messages.Holes.Held;

/// <summary>What fills <see cref="CliUserText.ProgramLinesLeftOut"/>: how many lines found no room to wait.</summary>
internal sealed record ProgramLinesLeftOutHoles(long Count);
