using System.Globalization;
using LouisAgent.Abstractions.Guardrails.Frames;
using LouisAgent.Abstractions.Logging;
using LouisAgent.Abstractions.Logging.Content;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Core.Agent.Messages;
using LouisAgent.Core.Agent.Messages.Holes.Oversized;
using LouisAgent.Core.Agent.Messages.Holes.Summaries;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Usage.Records;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Core.Agent.Turns.Guards;

/// <summary>
/// A tool result too big to send: condensed by a separate, tool-less model call so the chat's context isn't blown,
/// or cut short when that call fails, framed as the tool's either way. Both are recorded, so an oversized result can
/// be found again.
/// </summary>
/// <remarks>
/// Extract Class (Fowler), out of <see cref="ToolCallGuards"/>: the summary is its own job, with its own client, limits
/// and records, and the guards only decide when to ask for one.
/// </remarks>
/// <param name="summaryClient">
/// The client for summaries: the provider's, outside the tool loop, with its own usage record and its own trace span.
/// </param>
/// <param name="turns">
/// The turn's limits: the answer's length a summary may take, the result past which a summary is asked for (normal
/// source files stay whole), the length a failed summary's result is cut to, and the most of a result a summary is
/// written from, which keeps its request well inside a 200k-token context, even for token-dense diffs.
/// </param>
internal sealed class OversizedResults(IChatClient summaryClient, TurnLimits turns)
{
    /// <summary>The summary's own lines: a summary starting, and one that failed.</summary>
    private static readonly ILogger Log = AgentLogging.For<OversizedResults>();

    /// <summary>The label the summary's log lines carry, as the tool calls' do.</summary>
    private const string Tag = "TOOL";

    /// <summary>
    /// Condenses an oversized tool result with a separate, tool-less model call; falls back to cutting it short if that
    /// fails.
    /// </summary>
    internal async Task<string> SummariseAsync(
        string toolName, string arguments, string output, string? userRequest,
        CancellationToken cancellationToken = default)
    {
        string chars = output.Length.ToString("N0", CultureInfo.InvariantCulture);
        var size = new OversizedResultNoteHoles(toolName, chars);
        string note = MessageText.Format(AgentToolMessage.OversizedResultNote, size);
        // What the tool gave back is outside text, as is the summary written from it: each goes framed as the tool's.
        var source = new OutsideSource(OutsideSourceKind.ToolResult, toolName);
        string input = output.Length <= turns.SummaryInputCharacters
            ? new OutsideText(source, output).Framed()
            : Cut(source, output);

        try
        {
            var summarising = new ToolResultSummarisingHoles(toolName, chars);
            Log.Log(LogLevel.Information, AgentLogMessage.ToolResultSummarising, summarising, tag: Tag);
            var asked = new SummaryRequestHoles(userRequest ?? "(unknown)", toolName, arguments, input);
            var messages = new List<ChatMessage>
            {
                new(ChatRole.System, MessageText.Format(AgentToolMessage.SummarySystemPrompt)),
                new(ChatRole.User, MessageText.Format(AgentToolMessage.SummaryRequest, asked)),
            };
            ChatResponse response;
            // Its own scope: recorded as "summary", numbered apart from the turn's rounds.
            using (UsageScope.Begin(UsagePurpose.Summary))
                response = await summaryClient.GetResponseAsync(
                    messages, new ChatOptions { MaxOutputTokens = turns.OutputTokens }, cancellationToken);
            if (!string.IsNullOrWhiteSpace(response.Text))
            {
                var summarised = new SummarisedResultHoles(note, new OutsideText(source, response.Text).Framed());
                string summary = MessageText.Format(AgentToolMessage.SummarisedResult, summarised);
                ToolCallRecords.OversizedToolResult(toolName, arguments, output.Length, userRequest, "summarised",
                    summary.Length);
                return summary;
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            var failed = new SummaryFailedHoles(toolName, LogContent.Of(ex.Message));
            Log.Log(LogLevel.Warning, AgentLogMessage.SummaryFailed, failed);
        }

        // The cut is framed after it is made, so the frame closes whatever was cut away.
        string kept = ProcessRunner.Truncate(output, turns.ToolResultCharacters);
        string truncated = $"{note}\n{new OutsideText(source, kept).Framed()}";
        ToolCallRecords.OversizedToolResult(toolName, arguments, output.Length, userRequest, "truncated",
            truncated.Length);
        return truncated;
    }

    /// <summary>
    /// The start of an output too big even to summarise, framed, and after the frame how much of it the summary won't
    /// see.
    /// </summary>
    private string Cut(OutsideSource source, string output)
    {
        int kept = turns.SummaryInputCharacters;
        string unseen = (output.Length - kept).ToString("N0", CultureInfo.InvariantCulture);
        var cut = new SummaryInputCutHoles(unseen);
        string framed = new OutsideText(source, output[..kept]).Framed();
        return $"{framed}{MessageText.Format(AgentToolMessage.SummaryInputCut, cut)}";
    }
}
