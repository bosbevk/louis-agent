using LouisAgent.Choices;

namespace LouisAgent.Cli;

/// <summary>What the person types to a call put to them in the console, one letter each.</summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0024-choices-are-enums.md">ADR 0024: choices are enums</seealso>
internal enum ConsoleAnswer
{
    /// <summary>The call runs, this once.</summary>
    [WireName("y")] Yes,

    /// <summary>The call runs, and the same call with the same arguments for the rest of the chat.</summary>
    [WireName("a")] ForThisChat,

    /// <summary>The call doesn't run.</summary>
    [WireName("n")] No
}
