namespace LouisAgent.SessionStream.Wire.Requests.Approvals;

/// <summary>
/// A person's answer to one request for approval, the request named by the route, as an <see cref="ApprovalChoice"/>'s
/// wire name, and nothing else, so an answer can never say what the call is. A body that names none, or one this API
/// doesn't know, is refused.
/// </summary>
/// <param name="Answer">approved, approved_for_this_chat or rejected.</param>
public sealed record ApprovalAnswerRequest(string? Answer);
