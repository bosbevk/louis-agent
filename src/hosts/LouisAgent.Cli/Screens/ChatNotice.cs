namespace LouisAgent.Cli.Screens;

/// <summary>What kind of thing the chat has to say, apart from a reply.</summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0024-choices-are-enums.md">ADR 0024: choices are enums</seealso>
internal enum ChatNotice
{
    /// <summary>The answer to a command the person typed.</summary>
    CommandReply,

    /// <summary>A reply was stopped.</summary>
    Stopped,

    /// <summary>A reply or a single prompt failed.</summary>
    Failed
}
