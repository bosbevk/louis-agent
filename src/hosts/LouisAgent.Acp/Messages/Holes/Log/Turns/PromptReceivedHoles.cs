namespace LouisAgent.Acp.Messages.Holes.Log.Turns;

/// <summary>The prompt a turn got: how long it is, and its start, as much as the log's content setting shows.</summary>
public sealed record PromptReceivedHoles(int Chars, string Prompt);
