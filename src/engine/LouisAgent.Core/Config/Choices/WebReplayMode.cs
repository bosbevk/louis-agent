using System.ComponentModel;
using LouisAgent.Choices;

namespace LouisAgent.Core.Config.Choices;

/// <summary>
/// What a session does with the web input its tools read (ADR 0024): read the live web and save nothing, save every
/// visit, or answer only from what a recording saved, never opening the network.
/// </summary>
[TypeConverter(typeof(SettingChoiceConverter<WebReplayMode>))]
public enum WebReplayMode
{
    /// <summary>The default: the live web, nothing saved.</summary>
    Off,

    /// <summary>Every visit saved.</summary>
    Record,

    /// <summary>Only what a recording saved, never the network.</summary>
    Replay,
}
