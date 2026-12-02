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

    /// <summary>A request the person's new message wrote over before every request of its set had an answer.</summary>
    public string WrittenOver { get; init; } = "Not answered. You wrote instead.";

    /// <summary>{0} the skill the agent made, which waits for the person's decision.</summary>
    public string MadeASkill { get; init; } = "The agent made a skill, {0}. It can't be used until you decide.";

    /// <summary>
    /// {0} the skill's name, {1} the short hash of the version the buttons decide on: where to read all of it first.
    /// </summary>
    public string ReadTheSkill { get; init; } = "Read all of it first with /skills {0}. This is version {1}.";

    /// <summary>The button that lets every chat use the skill.</summary>
    public string ApproveForEveryChat { get; init; } = "Approve for every chat";

    /// <summary>The button that lets this chat use the skill, and no other.</summary>
    public string KeepForThisChat { get; init; } = "Only this chat";

    /// <summary>The line on a skill's card approved for every chat.</summary>
    public string ApprovedForEveryChat { get; init; } = "Approved for every chat.";

    /// <summary>The line on a skill's card kept for this chat.</summary>
    public string KeptForThisChat { get; init; } = "Kept for this chat only.";
}
