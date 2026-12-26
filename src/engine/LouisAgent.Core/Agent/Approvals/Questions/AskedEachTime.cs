using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Agent.Approvals.Questions;

/// <summary>
/// The mark on a question whose call is asked about every time: the engine refuses a "yes for this chat" on it, so a
/// screen leaves that answer out. No public method puts it, but it is plain data on the question, so it is still there
/// after a restart and is only as safe as the chat's history.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0138-a-call-waits-for-a-person-bound-to-its-answer.md">ADR 0138: a call waits for a person, bound to its answer</seealso>
public static class AskedEachTime
{
    /// <summary>The mark itself, as the chat's history keeps it.</summary>
    private static readonly HistoryMark EachTime = new("asked_each_time");

    /// <summary>Whether this question's call is asked about every time.</summary>
    public static bool On(ToolApprovalRequestContent request) => EachTime.IsOn(request);

    /// <summary>
    /// Marks each question among these contents, unless its own tool is on the list the turn opened with and isn't
    /// asked about every time.
    /// </summary>
    /// <param name="contents">What the model's reply holds.</param>
    /// <param name="gated">The turn's tools, as the host's policy left them when the turn opened.</param>
    internal static void Mark(IEnumerable<AIContent> contents, IReadOnlyList<AITool> gated)
    {
        foreach (var request in contents.OfType<ToolApprovalRequestContent>())
        {
            if (request.ToolCall is not FunctionCallContent call) continue;
            // The first function by its exact name, which is the one the tool loop finds.
            var tool = gated.OfType<AIFunctionDeclaration>().FirstOrDefault(sent => sent.Name == call.Name);
            // When in doubt, a yes counts once: without that tool on the list, the question gets the mark.
            if (tool is not null && tool.GetService<EachTimeTool>() is null) continue;

            EachTime.PutOn(request);
        }
    }
}
