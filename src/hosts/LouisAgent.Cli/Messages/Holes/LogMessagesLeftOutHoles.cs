namespace LouisAgent.Cli.Messages.Holes;

/// <summary>What fills <see cref="CliUserText.LogMessagesLeftOut"/>: how many messages found no room to wait.</summary>
internal sealed record LogMessagesLeftOutHoles(long Count);
