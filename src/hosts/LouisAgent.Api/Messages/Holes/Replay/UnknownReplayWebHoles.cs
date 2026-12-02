namespace LouisAgent.Api.Messages.Holes.Replay;

/// <summary>A session's replay web value no mode has: the value sent, and the modes there are.</summary>
public sealed record UnknownReplayWebHoles(string Value, string Supported);
