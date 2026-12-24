namespace LouisAgent.Cli.Messages.Holes.Held;

/// <summary>What fills <see cref="CliUserText.LogMessagesLeftOut"/>: how many messages found no room to wait.</summary>
internal sealed record LogMessagesLeftOutHoles(long Count);
