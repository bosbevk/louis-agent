using LouisAgent.SessionStream.Wire.Requests.Approvals;
using LouisAgent.Web.Chats.Approvals;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Turns.Approvals;

/// <summary>
/// The card that asks the person about one call the agent wants to make: approve it, approve it and the same call
/// for the rest of the chat, or reject it, then the answer; the answer itself goes to whoever runs the chat.
/// </summary>
public partial class ApprovalCard
{
    /// <summary>The request the card asks about.</summary>
    [Parameter, EditorRequired]
    public PendingApproval Request { get; set; } = default!;

    /// <summary>Told of the person's answer.</summary>
    [Parameter]
    public EventCallback<ApprovalAnswer> OnAnswer { get; set; }

    /// <summary>Someone answers through this chat; a recording, say, has nobody, and draws no buttons.</summary>
    [Parameter]
    public bool CanAnswer { get; set; } = true;

    /// <summary>What the card asks, in the app's words.</summary>
    private string Asks => string.Format(Text.Approvals.WantsToRun, Request.ToolName);

    /// <summary>The line that shows how the request ended, in the app's words.</summary>
    private string Answered => Request.State switch
    {
        ApprovalState.Approved => Text.Approvals.Approved,
        ApprovalState.ApprovedForThisChat => Text.Approvals.ApprovedForThisChat,
        ApprovalState.WrittenOver => Text.Approvals.WrittenOver,
        _ => Text.Approvals.Rejected
    };

    /// <summary>The person lets the call run, this once.</summary>
    private Task ApproveAsync() => AnswerAsync(ApprovalChoice.Approved);

    /// <summary>The person lets the call run, and the same call for the rest of the chat.</summary>
    private Task ApproveForThisChatAsync() => AnswerAsync(ApprovalChoice.ApprovedForThisChat);

    /// <summary>The person keeps the call from running.</summary>
    private Task RejectAsync() => AnswerAsync(ApprovalChoice.Rejected);

    /// <summary>Hands the answer on for this request.</summary>
    private Task AnswerAsync(ApprovalChoice choice)
    {
        var answer = new ApprovalAnswer(Request, choice);
        return OnAnswer.InvokeAsync(answer);
    }
}
