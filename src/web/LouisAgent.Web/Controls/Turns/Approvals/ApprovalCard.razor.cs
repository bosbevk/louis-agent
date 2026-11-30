using LouisAgent.Web.Chats.Approvals;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Turns.Approvals;

/// <summary>
/// The card that asks the person about one call the agent wants to make: approve or reject, then the answer; the
/// answer itself goes to whoever runs the chat.
/// </summary>
public partial class ApprovalCard
{
    /// <summary>The request the card asks about.</summary>
    [Parameter, EditorRequired]
    public PendingApproval Request { get; set; } = default!;

    /// <summary>Told of the person's answer.</summary>
    [Parameter]
    public EventCallback<ApprovalAnswer> OnAnswer { get; set; }

    /// <summary>What the card asks, in the app's words.</summary>
    private string Asks => string.Format(Text.Approvals.WantsToRun, Request.ToolName);

    /// <summary>The person lets the call run.</summary>
    private Task ApproveAsync() => OnAnswer.InvokeAsync(new ApprovalAnswer(Request, Approved: true));

    /// <summary>The person keeps the call from running.</summary>
    private Task RejectAsync() => OnAnswer.InvokeAsync(new ApprovalAnswer(Request, Approved: false));
}
