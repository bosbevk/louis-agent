using System.Globalization;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Config.Models;
using LouisAgent.Core.Delegation.Addresses;
using LouisAgent.Core.Delegation.Messages;
using LouisAgent.Core.Delegation.Messages.Holes.SubSessions;
using LouisAgent.Core.Delegation.SubSessions.Streams;
using LouisAgent.Core.Sessions.SubSessions;

namespace LouisAgent.Core.Delegation.SubSessions;

/// <summary>
/// How a sub-session's answers, its failures too, are labelled and rolled up: an asked agent
/// (<c>AskAgentTools.Kind</c>) or a lookup agent (<c>LookupAsk.Kind</c>). The label names the child in errors and in
/// the live events; the ledger model is the roll-up row's.
/// </summary>
/// <param name="Address">
/// The address an asked agent was opened for, kept with it; none for the others.
/// </param>
/// <param name="Pair">The model and effort an asked agent was opened on, kept with it; none for the others.</param>
internal sealed record SubSessionKind(
    string Kind,
    string Label,
    string LedgerModel,
    Func<OpenSubSession, SubSessionMessenger.SubSessionReply, string> KeptAnswer,
    Func<SubSessionMessenger.SubSessionReply, string> Answer,
    string? Llm = null,
    AgentAddress? Address = null,
    ModelPair? Pair = null)
{
    /// <summary>What the model reads when this child didn't finish in the time it had.</summary>
    public string TimedOut(TimeSpan timeout)
    {
        var late = new SubSessionTimedOutHoles(Label,
            timeout.TotalMinutes.ToString("0.##", CultureInfo.InvariantCulture));
        return MessageText.Format(SubSessionToolMessage.SubSessionTimedOut, late);
    }

    /// <summary>What the model reads when this child's server couldn't be reached, with the reason.</summary>
    public string Failed(string reason)
    {
        var failed = new SubSessionFailedHoles(Label, reason);
        return MessageText.Format(SubSessionToolMessage.SubSessionFailed, failed);
    }

    /// <summary>What the model reads when this child's reply couldn't be read, with the reason.</summary>
    public string Unreadable(string reason)
    {
        var unreadable = new SubSessionUnreadableHoles(Label, reason);
        return MessageText.Format(SubSessionToolMessage.SubSessionUnreadable, unreadable);
    }
}
