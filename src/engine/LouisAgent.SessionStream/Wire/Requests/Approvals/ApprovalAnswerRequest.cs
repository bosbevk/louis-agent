namespace LouisAgent.SessionStream.Wire.Requests.Approvals;

/// <summary>
/// A person's answer to one request for approval, the request named by the route: yes or no, and nothing else, so an
/// answer can never say what the call is. A body that says neither is refused.
/// </summary>
/// <param name="Approved">Yes runs the call once the turn goes on; no tells the model the person said no.</param>
public sealed record ApprovalAnswerRequest(bool? Approved);
