namespace LouisAgent.Web.Chats.Approvals;

/// <summary>The person's answer to one request, as a card's button gives it.</summary>
/// <param name="Request">The request answered.</param>
/// <param name="Approved">
/// Yes runs the call once every request has its answer; no tells the agent the person said no.
/// </param>
public sealed record ApprovalAnswer(PendingApproval Request, bool Approved);
