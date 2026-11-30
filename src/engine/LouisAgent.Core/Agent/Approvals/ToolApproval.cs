namespace LouisAgent.Core.Agent.Approvals;

/// <summary>What a host's policy says about one tool in a chat: run it, ask the person first, or refuse it.</summary>
public enum ToolApproval
{
    /// <summary>The tool runs when the model calls it.</summary>
    Run,

    /// <summary>The call stops before it runs, and the person in the chat is asked to approve or reject it.</summary>
    Ask,

    /// <summary>
    /// The tool stays in the chat's list, but a call to it never runs and the model is told this chat may not.
    /// </summary>
    Refuse,
}
