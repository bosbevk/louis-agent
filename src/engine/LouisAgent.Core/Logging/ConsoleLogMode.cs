using System.ComponentModel;
using LouisAgent.Choices;

namespace LouisAgent.Core.Logging;

/// <summary>
/// Which log lines a person sees on the console (<c>Agent:ConsoleLog</c>), read by name as the host starts. A warning
/// or an error is on the screen whichever is chosen, and the run's log file and a collector get every line.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0024-choices-are-enums.md">ADR 0024: choices are enums</seealso>
[TypeConverter(typeof(SettingChoiceConverter<ConsoleLogMode>))]
public enum ConsoleLogMode
{
    /// <summary>Every line.</summary>
    All,

    /// <summary>Warnings and errors, so a chat's screen is left to the chat.</summary>
    Warnings,
}
