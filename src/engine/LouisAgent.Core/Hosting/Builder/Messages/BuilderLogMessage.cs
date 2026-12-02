using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Hosting.Builder.Messages.Holes;

namespace LouisAgent.Core.Hosting.Builder.Messages;

/// <summary>Log lines for a host the builder made, as it runs and stops.</summary>
public enum BuilderLogMessage
{
    [Description(
        """
        The run didn't finish within {Seconds} seconds of the host being asked to stop,
        so the host stops without it.
        """)]
    [Holes(typeof(RunAbandonedHoles))]
    RunAbandoned,

    [Description("The run that was left behind at the host's stop failed afterwards.")]
    AbandonedRunFailed
}
