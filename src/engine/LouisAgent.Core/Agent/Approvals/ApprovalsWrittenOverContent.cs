using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Agent.Approvals;

/// <summary>
/// The requests for approval a person's new message wrote over: their set wasn't whole, so the engine rejects every
/// request of it, an answered one too, and nothing from it runs. The engine says so on the turn's stream, before
/// anything else of the turn, so a host can show it as it happens; it never joins the chat's history.
/// </summary>
/// <param name="requestIds">Each written-over request's id, in the order the requests were asked.</param>
public sealed class ApprovalsWrittenOverContent(IReadOnlyList<string> requestIds) : AIContent
{
    /// <summary>Each written-over request's id, in the order the requests were asked.</summary>
    public IReadOnlyList<string> RequestIds { get; } = requestIds;
}
