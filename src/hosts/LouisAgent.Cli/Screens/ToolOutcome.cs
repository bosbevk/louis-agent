namespace LouisAgent.Cli.Screens;

/// <summary>What became of a tool call, as far as the chat itself knows.</summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0024-choices-are-enums.md">ADR 0024: choices are enums</seealso>
internal enum ToolOutcome
{
    /// <summary>It gave an answer. A tool that failed politely gives one too, so this is no praise.</summary>
    Done,

    /// <summary>It ended in an exception.</summary>
    Failed,

    /// <summary>The person said no, so it never ran.</summary>
    Refused,

    /// <summary>The person didn't answer every question it was asked with, so it never ran.</summary>
    NotRun,

    /// <summary>Nobody can say whether it ran, so the person checks before they repeat it.</summary>
    MayHaveRun
}
