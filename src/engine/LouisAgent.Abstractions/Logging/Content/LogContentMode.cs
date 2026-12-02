using System.ComponentModel;
using LouisAgent.Choices;

namespace LouisAgent.Abstractions.Logging.Content;

/// <summary>
/// What a log line shows of the values it was given (<c>Agent:LogContent</c>), read by name as the host starts
/// (ADR 0024).
/// </summary>
[TypeConverter(typeof(SettingChoiceConverter<LogContentMode>))]
public enum LogContentMode
{
    /// <summary>
    /// A keyed hash and the length of each value: what ran, in what order, how long, how it ended; never what it was
    /// given.
    /// </summary>
    Hashed,

    /// <summary>The values themselves, for a developer's own machine and never a hosted instance.</summary>
    Full,
}
