using System.Collections.Concurrent;
using System.Text.Json;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Agent.Messages;
using LouisAgent.Core.Agent.Messages.Holes.Replay;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Sessions.Replay;
using LouisAgent.Core.Sessions.Replay.Store;
using LouisAgent.Core.Sessions.SubSessions;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Agent.Replay;

/// <summary>
/// A tool whose answers are recorded on a live run and played back on a free replay, so a replay never reads the
/// world again: a doc that changed since, or a page, can't change what the model is handed. A call that asked another
/// agent keeps the model and effort that agent ran on beside its answer (<see cref="RecordedStart"/>), so a replay
/// still shows them.
/// </summary>
/// <remarks>
/// Decorator (Gang of Four), on Microsoft.Extensions.AI's own <see cref="DelegatingAIFunction"/>, which hands the
/// tool's name, schema and method through, so the guards and the model see the same tool. It is the shape the web's
/// seams take (<c>RecordedSearchProvider</c>), and Fowler's self-initializing fake, as the model's replay is: one
/// pattern for every seam. It wraps each tool rather than a step inside the guards or a subclass of the tool loop, and
/// plays back only with the model, as <c>ModelReplayChatClient</c> does, since a recorded answer belongs to the
/// recorded model's call.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0134-an-eval-is-one-file-of-conversations.md">ADR 0134: an eval is one file of conversations</seealso>
public sealed class RecordedTool(AIFunction inner, ReplayStore store) : DelegatingAIFunction(inner)
{
    /// <summary>
    /// Microsoft's options, written compact: indented JSON breaks its lines with the system's own newline, so a key
    /// recorded on Linux would miss on Windows.
    /// </summary>
    private static readonly JsonSerializerOptions Compact =
        new(AIJsonUtilities.DefaultOptions) { WriteIndented = false };

    /// <summary>
    /// The tool, recorded around when the engine keeps recordings. A tool that is only declared, such as one Rider
    /// runs, isn't ours to run, so it stays as it is.
    /// </summary>
    public static AITool Around(AITool tool, ReplayStore? store) =>
        store is not null && tool is AIFunction function ? new RecordedTool(function, store) : tool;

    /// <summary>Whether this records around that tool, so the registry can take it out by the tool it added.</summary>
    public bool Wraps(AITool tool) => ReferenceEquals(InnerFunction, tool);

    /// <summary>
    /// The trial a call now would be played back from, or none when the tool would run: what the audit asks before
    /// the call, so it never records as run a call that won't.
    /// </summary>
    public string? PlayingBack() => ReplayTrial.PlayingBackTheModel?.Of;

    /// <summary>
    /// Records the call while the session's trial records, plays it back while the trial replays the model too, and
    /// otherwise just runs it, a replay with a live model included.
    /// </summary>
    protected override async ValueTask<object?> InvokeCoreAsync(AIFunctionArguments arguments,
        CancellationToken cancellationToken)
    {
        if (PlayingBack() is { } played) return await ReplayAsync(played, arguments, cancellationToken);

        return ReplayTrial.Current is { Mode: WebReplayMode.Record } trial
            ? await RecordAsync(trial.Of, arguments, cancellationToken)
            : await base.InvokeCoreAsync(arguments, cancellationToken);
    }

    /// <summary>
    /// The call as the store keys it: this tool's name, the model's id for the call the tool loop is running, and the
    /// arguments the model wrote.
    /// </summary>
    private ReplayAsk AskOf(AIFunctionArguments arguments)
    {
        var written = new Dictionary<string, object?>(arguments);
        var key = new ToolKey(Name, CallId, JsonSerializer.Serialize(written, Compact));
        return ReplayAsk.Of(ReplayKind.Tool, key);
    }

    /// <summary>
    /// The model's id for the call the tool loop is running, which the call's sub-sessions are tagged with.
    /// </summary>
    private static string? CallId => FunctionInvokingChatClient.CurrentContext?.CallContent.CallId;

    /// <summary>
    /// Runs the tool, saves what it answered or why it failed, with the start of each session it opened, and hands the
    /// answer on as it is.
    /// </summary>
    private async Task<object?> RecordAsync(string trial, AIFunctionArguments arguments,
        CancellationToken cancellationToken)
    {
        ReplayAsk ask = AskOf(arguments);
        string? call = CallId;
        // Every event the call's sub-sessions stream still reaches the host's feed; the starts are kept as well.
        var starts = new ConcurrentQueue<SubSessionEvent>();
        using var keeping = SubSessionFeed.ObserveAlongside(seen =>
        {
            if (seen.IsStart && seen.ToolUseId == call) starts.Enqueue(seen);
        });

        object? answer;
        try
        {
            answer = await base.InvokeCoreAsync(arguments, cancellationToken);
        }
        // A cancel isn't the tool's answer, so it isn't kept; any other failure is, by its message, which is what the
        // model is handed.
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            await store.SaveFailureAsync(trial, ask, failure.Message, cancellationToken);
            throw;
        }

        JsonElement saved = JsonSerializer.SerializeToElement(answer, AIJsonUtilities.DefaultOptions);
        var kept = starts.IsEmpty ? null : starts.Select(RecordedStart.Of).ToList();
        await store.SaveAnswerAsync(trial, ask, saved, kept, cancellationToken);
        return answer;
    }

    /// <summary>
    /// The recorded answer to this call, the tool never run, as the JSON it was, or its failure thrown again; a call
    /// the recording never saw is a <see cref="ToolReplayMissException"/>.
    /// </summary>
    private async Task<object?> ReplayAsync(string trial, AIFunctionArguments arguments,
        CancellationToken cancellationToken)
    {
        if (await store.FindAsync<JsonElement>(trial, AskOf(arguments), cancellationToken) is not { } found)
        {
            var miss = new ToolReplayMissHoles(Name, trial);
            throw new ToolReplayMissException(MessageText.Format(AgentErrorMessage.ToolReplayMiss, miss));
        }

        JsonElement recorded = found.OrThrow(error => new InvalidOperationException(error));

        // The sessions the call opened live start again in the parent's stream, so it shows which model each ran on.
        if (found is ReplayAnswer<JsonElement>.Answered { SubSessionStarts: var starts })
            foreach (SubSessionEvent start in starts)
                SubSessionFeed.Report(start);

        // Microsoft's tools hand even text back as JSON, so handing the JSON on gives the model the same bytes.
        return recorded.ValueKind == JsonValueKind.Null ? null : recorded;
    }
}
