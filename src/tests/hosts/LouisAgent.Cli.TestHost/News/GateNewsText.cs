using System.ComponentModel;
using LouisAgent.Abstractions.Messages;

namespace LouisAgent.Cli.TestHost.News;

/// <summary>What the test program shows of its gate, and what its model says before the gate opens.</summary>
public enum GateNewsText
{
    [Description("The gate opened")] GateOpened,

    [Description("The gate opened {Times} times")]
    [Holes(typeof(GateOpenedTimesHoles))]
    GateOpenedTimes,

    [Description("Type half a sentence and wait: the gate opens every three seconds, until you send it.")]
    GateWillOpen
}
