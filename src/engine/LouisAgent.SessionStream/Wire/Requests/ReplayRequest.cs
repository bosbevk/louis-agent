namespace LouisAgent.SessionStream.Wire.Requests;

/// <summary>
/// What an eval session asks of the web, the <c>replay</c> of <c>POST /v1/sessions</c>. Sending it, even an empty
/// <c>{}</c>, is what marks a session as an eval, and only a session with a run tag may send one.
/// </summary>
/// <param name="Web">Off, record or replay; none sent is the instance's <c>Agent:WebReplay</c>.</param>
/// <param name="Of">The recorded trial: a replay reads it, a sub-session records into its parent's.</param>
/// <param name="Model">Whether the model's answers replay too; only with web <c>replay</c>.</param>
public sealed record ReplayRequest(string? Web, string? Of, bool Model = false);
