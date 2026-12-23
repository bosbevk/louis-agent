namespace LouisAgent.Cli.Tests.Terminal;

/// <summary>Something that happened beside the writing, and the rows that stood on the screen by then.</summary>
internal sealed record Moment(string What, IReadOnlyList<string> Rows);
