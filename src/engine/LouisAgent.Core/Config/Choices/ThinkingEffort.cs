using System.ComponentModel;
using LouisAgent.Choices;

namespace LouisAgent.Core.Config.Choices;

/// <summary>
/// How hard a model reasons before it answers, a profile's <c>Thinking</c> (ADR 0024): none at all, a little, a fair
/// amount, or as much as it can.
/// </summary>
[TypeConverter(typeof(SettingChoiceConverter<ThinkingEffort>))]
public enum ThinkingEffort
{
    /// <summary>No reasoning before the answer.</summary>
    Off,

    /// <summary>A little reasoning.</summary>
    Low,

    /// <summary>A fair amount of reasoning.</summary>
    Medium,

    /// <summary>As much reasoning as the model will do.</summary>
    High,
}
