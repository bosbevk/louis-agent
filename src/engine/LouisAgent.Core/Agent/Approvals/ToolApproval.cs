namespace LouisAgent.Core.Agent.Approvals;

/// <summary>
/// What a host's policy says about one tool in a chat: run it, ask the person first, ask them every time, or refuse it.
/// </summary>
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

    /// <summary>
    /// The person is asked as with <see cref="Ask"/>, and the question is marked as one to ask every time, for a call
    /// where a yes should count only once.
    /// </summary>
    // Last, so the others keep their numbers: a policy compiled without it never has its Refuse read as a question.
    AskEachTime,
}
