using LouisAgent.Cli.Screens;

namespace LouisAgent.Cli.Replies;

/// <summary>A call that ended.</summary>
/// <param name="Outcome">What became of it.</param>
/// <param name="Call">
/// The tool and its arguments in a few words, when several calls were open together and a reader needs to know which.
/// </param>
internal sealed record EndedCall(ToolOutcome Outcome, string? Call);
