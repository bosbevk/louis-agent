using LouisAgent.Core.Agent.EngineTools.Clock.Messages.Holes;
using System.ComponentModel;
using LouisAgent.Abstractions.Messages;

namespace LouisAgent.Core.Agent.EngineTools.Clock.Messages;

/// <summary>
/// What the clock tool tells the model. The member's <c>[Description]</c> is the text, and its named holes are the
/// record it names, filled by <c>MessageText.Format</c>.
/// </summary>
public enum ClockToolMessage
{
    [Description("{Weekday} {Date}, {Time} in {Zone} (UTC{Offset}). ISO: {Iso}. Week {Week}. Part of the day: {Part}.")]
    [Holes(typeof(TodayHoles))]
    Today,
}
