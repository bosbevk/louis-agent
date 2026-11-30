namespace LouisAgent.Web.Chats.Approvals;

/// <summary>
/// What became of an answer or a decision the person sent: whether the turn may now go on, and, when the API refused
/// it, why, in the app's words.
/// </summary>
/// <param name="GoesOn">Every request of the turn has its answer, so the turn they send may be played.</param>
/// <param name="Refusal">Why the API refused it; none when it was taken.</param>
public sealed record DecisionSent(bool GoesOn, string? Refusal);
