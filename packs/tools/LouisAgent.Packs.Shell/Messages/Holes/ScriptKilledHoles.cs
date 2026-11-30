namespace LouisAgent.Packs.Shell.Messages.Holes;

/// <summary>How long a script ran before it was killed, in seconds.</summary>
public sealed record ScriptKilledHoles(int Seconds);
