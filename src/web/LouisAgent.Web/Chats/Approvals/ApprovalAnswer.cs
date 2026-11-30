using LouisAgent.SessionStream.Wire.Requests.Approvals;

namespace LouisAgent.Web.Chats.Approvals;

/// <summary>The person's answer to one request, as a card's button gives it.</summary>
/// <param name="Request">The request answered.</param>
/// <param name="Choice">
/// This once, this call and any identical one for the rest of the chat, or no; a yes runs once every request has its
/// answer, a no tells the agent the person said no.
/// </param>
public sealed record ApprovalAnswer(PendingApproval Request, ApprovalChoice Choice);
