using System.Text.Json;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Agent.Approvals.Questions;

/// <summary>
/// The mark on a question whose call is asked about every time, so a screen knows to leave "yes for this chat" out. The
/// engine puts it, and it stays with the question in the chat's history, also after a restart.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0138-a-call-waits-for-a-person-bound-to-its-answer.md">ADR 0138: a call waits for a person, bound to its answer</seealso>
public static class AskedEachTime
{
    /// <summary>The mark's name among the question's own properties.</summary>
    private const string MarkName = "asked_each_time";

    /// <summary>Whether this question's call is asked about every time.</summary>
    public static bool On(ToolApprovalRequestContent request) =>
        request.AdditionalProperties?.TryGetValue(MarkName, out var mark) == true &&
        mark is true or JsonElement { ValueKind: JsonValueKind.True }; // A saved chat read back holds a JSON true.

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
            // The tool by its exact name, the first one, which is the one the tool loop runs.
            var tool = gated.FirstOrDefault(sent => sent.Name == call.Name);
            // When in doubt, a yes counts once: without that tool on the list, the question gets the mark.
            if (tool is not null && tool.GetService<EachTimeTool>() is null) continue;

            request.AdditionalProperties ??= [];
            request.AdditionalProperties[MarkName] = true;
        }
    }
}
