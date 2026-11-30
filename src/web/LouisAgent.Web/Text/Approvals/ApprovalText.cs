namespace LouisAgent.Web.Text.Approvals;

/// <summary>
/// The words of the card that asks the person about a call the agent wants to make, so each app can show them in its
/// own language. English by default. Templates use numbered holes for <see cref="string.Format(string, object?[])"/>.
/// </summary>
public sealed record ApprovalText
{
    /// <summary>{0} the tool the agent wants to call.</summary>
    public string WantsToRun { get; init; } = "The agent wants to run {0}.";

    /// <summary>The button that lets the call run.</summary>
    public string Approve { get; init; } = "Approve";

    /// <summary>
    /// The button that lets the call run, and the same call with the same arguments for the rest of the chat.
    /// </summary>
    public string ApproveForThisChat { get; init; } = "Approve for this chat";

    /// <summary>The button that keeps the call from running.</summary>
    public string Reject { get; init; } = "Reject";

    /// <summary>The line on a card the person approved.</summary>
    public string Approved { get; init; } = "Approved.";

    /// <summary>The line on a card the person approved for the rest of the chat.</summary>
    public string ApprovedForThisChat { get; init; } = "Approved for this chat.";

    /// <summary>The line on a card the person rejected.</summary>
    public string Rejected { get; init; } = "Rejected.";
}
