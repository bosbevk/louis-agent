using LouisAgent.Api.Config.Limits;
using LouisAgent.Abstractions.Sessions;
using System.Net.ServerSentEvents;
using System.Threading.Channels;
using LouisAgent.Abstractions.Logging;
using LouisAgent.Api.Messages;
using LouisAgent.Api.Messages.Holes.Turns;
using LouisAgent.Api.Sessions.Budgets;
using LouisAgent.Api.Sessions.Log;
using LouisAgent.Api.Sessions.Prompts;
using LouisAgent.Api.Sessions.Requests;
using LouisAgent.SessionStream.Wire.Requests;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Sessions.SubSessions;
using LouisAgent.Api.Sessions.Store;
using LouisAgent.Api.Sessions.Streaming;
using LouisAgent.Core.Usage.Budgets;
using LouisAgent.Core.Usage.Records;
using LouisAgent.SessionStream;
using Microsoft.Extensions.AI;

namespace LouisAgent.Api.Sessions;

/// <summary>
/// One turn of a session as the API streams it: the prompt built from the message and its attachments, then the
/// engine's updates as Claude-style events, a sub-session's events live among them, and the turn's usage at the end.
/// </summary>
internal static class TurnStream
{
    /// <summary>
    /// The prompt for a message: <see cref="TurnPrompt"/>'s, its words, its attachments and its page, each cut at the
    /// host's length.
    /// </summary>
    public static string BuildPrompt(SendMessageRequest request, ApiLimits limits) => TurnPrompt.Of(request, limits);

    /// <summary>
    /// Runs the turn a message opens and streams it: a user's command answered at once, or the engine's updates as the
    /// session's format writes them, a sub-session's events among them, and the turn's end or its failure with its
    /// kind.
    /// </summary>
    /// <param name="check">
    /// The site's budgets, asked before each of the turn's model requests; with none, nothing is asked.
    /// </param>
    /// <param name="tags">
    /// The chat's tags for this turn, a visitor's day tag worked out for it; the tags it opened with when none are
    /// given.
    /// </param>
    /// <param name="principal">
    /// Whom the request that sent the message is for, as its key gate named them; none leaves the turn's lines
    /// unattributed.
    /// </param>
    public static IAsyncEnumerable<SseItem<string>> StreamTurnAsync(
        AgentEngine engine, AgentSession session, string prompt, CancellationTokenSource turn, TurnLog? log = null,
        TurnSave? save = null, IBudgetCheck? check = null, UsageTags? tags = null, TurnPrincipal? principal = null) =>
        StreamAsync(engine, session, TurnInput.Of(prompt), turn, log, save, check, tags, principal);

    /// <summary>
    /// Runs the turn the person's answers to the chat's requests for approval send, streamed as a message's turn is,
    /// for whom the request that asked it to go on is for.
    /// </summary>
    public static IAsyncEnumerable<SseItem<string>> StreamAnswersAsync(
        AgentEngine engine, AgentSession session, CancellationTokenSource turn, TurnLog? log = null,
        TurnSave? save = null, IBudgetCheck? check = null, UsageTags? tags = null, TurnPrincipal? principal = null) =>
        StreamAsync(engine, session, TurnInput.Answers, turn, log, save, check, tags, principal);

    /// <summary>
    /// One turn, opened by the person's words or their answers, streamed in the session's format; what the turn used
    /// counts toward the session, and what it added is saved, however it ends.
    /// </summary>
    private static async IAsyncEnumerable<SseItem<string>> StreamAsync(
        AgentEngine engine, AgentSession session, TurnInput input, CancellationTokenSource turn, TurnLog? log,
        TurnSave? save, IBudgetCheck? check, UsageTags? tags, TurnPrincipal? principal)
    {
        var stream = StreamFormats.Create(session.StreamFormat, session.Id, session.Toolsets, session.Role,
            session.Pair);
        UsageScope? usage = null;
        var tools = new List<string>();
        // The turn's number as it starts: its usage and its log line carry it, though the answers kept first move
        // the stored turns' numbers on.
        int number = session.Turns;
        try
        {
            yield return stream.Start();
            // The drafts already waiting, so the turn's end tells the chat only of a skill this turn made.
            var waitingBefore = session.Conversation.DraftsAwaitingDecision.ToHashSet(StringComparer.Ordinal);

            // The engine's typed commands are answered directly, never by the model (so they have no usage).
            // Only the operator's line in their own chat is one: a visitor's chat, and one an agent asked for, send it
            // on as words.
            if (input.Prompt is { } prompt && session.TakesCommands &&
                await AnswerCommandAsync(engine, session, prompt, turn.Token) is { } commandReply)
            {
                foreach (var item in stream.Text(commandReply)) yield return item;
                foreach (var item in stream.Stop("end_turn", null)) yield return item;
                yield break;
            }

            // This is an async iterator, so a scope it makes current is lost at its first yield: the scope is activated
            // around each step of the engine's stream instead, which is where the model requests run.
            // The site's budgets ride on the turn's scope, so each of its model requests asks them first, under the
            // turn's tags, which its ledger records carry too.
            usage = UsageScope.Begin(host: "api", session: session.Id, turn: number, tags: tags ?? session.Tags,
                check: check);
            // The person's answers are kept as a turn of their own before any call they approve runs, and the rest
            // of the turn is saved after them.
            Func<ChatMessage, CancellationToken, Task>? keepAnswersFirst = save is null
                ? null
                : async (answers, token) => save = await save.KeepAnswersFirstAsync(session, answers, token);
            await using var updates = input.UpdatesFrom(engine, session.Conversation, keepAnswersFirst, turn.Token)
                .GetAsyncEnumerator(turn.Token);
            string stopReason = "end_turn";
            string? error = null;
            var errorKind = StreamErrorKind.Api;
            // A sub-session's events (AskAgent) arrive while its tool call runs, so the next update is
            // awaited alongside them and they are sent as they come: the chat shows the subagent's work live. The
            // model still gets only the sub-session's answer.
            var subSessions = Channel.CreateUnbounded<SubSessionEvent>();
            while (true)
            {
                Task<bool> next;
                using (TurnAmbience.Enter(session, usage, principal, e => subSessions.Writer.TryWrite(e)))
                    next = updates.MoveNextAsync().AsTask();

                try
                {
                    while (!next.IsCompleted)
                    {
                        await Task.WhenAny(next, subSessions.Reader.WaitToReadAsync().AsTask());
                        while (subSessions.Reader.TryRead(out var sub)) yield return stream.SubSession(sub);
                    }
                }
                finally
                {
                    // Still running here only when the client left at one of those events. The engine's stream can't
                    // be closed in the middle of a step, so the step is stopped and waited for, and then the turn is
                    // saved and the chat let go. How it ends no longer matters: nobody is reading.
                    if (!next.IsCompleted)
                    {
                        await turn.CancelAsync().ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
                        await ((Task)next).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
                    }
                }

                while (subSessions.Reader.TryRead(out var sub)) yield return stream.SubSession(sub);

                try
                {
                    if (!await next) break;
                }
                catch (OperationCanceledException)
                {
                    stopReason = "cancelled";
                    break;
                }
                catch (Exception ex)
                {
                    var failed = new TurnFailedHoles(session.Id);
                    AgentLogging.LoggerFactory.CreateLogger("LouisAgent.Api").Log(LogLevel.Error,
                        ApiLogMessage.TurnFailed, failed, exception: ex, tag: "API");
                    // The exception is in the log line above; the chat gets a plain sentence, never its text.
                    // A replay with no recorded answer is streamed as its own kind, so a reader can tell it.
                    error = StreamErrorKinds.MessageFor(ex, session.FromAVisitor);
                    errorKind = StreamErrorKinds.Of(ex);
                    break;
                }

                foreach (var content in updates.Current.Contents)
                {
                    // The turn log keeps each tool the turn called, by name, once.
                    if (content is FunctionCallContent call && !tools.Contains(call.Name)) tools.Add(call.Name);
                    foreach (var item in stream.Content(content)) yield return item;
                }

                foreach (var item in WarningsOf(usage, stream, session)) yield return item;
            }

            // A warning given before the request that ended the turn, a stopped one too, is still said.
            foreach (var item in WarningsOf(usage, stream, session)) yield return item;

            // Each skill the turn made waits for the person's decision, so the chat shows its card.
            foreach (var item in await DraftsOfAsync(engine, session, waitingBefore, stream, turn.Token))
                yield return item;

            // The stream has ended (or thrown), so every request of the turn, a cancelled or failed one too, is in the
            // scope. None when no request returned (e.g. the first one failed): there is nothing to report.
            IReadOnlyList<UsageRecord> turnRecords = usage.Records;
            TurnUsage? turnUsage = engine.RecordsUsage && turnRecords.Count > 0
                ? TurnUsage.From(turnRecords, engine.Display)
                : null;
            if (error is not null)
            {
                foreach (var item in stream.Fail(errorKind, error, turnUsage)) yield return item;
            }
            else
            {
                foreach (var item in stream.Stop(stopReason, turnUsage)) yield return item;
            }
        }
        finally
        {
            // Here rather than after the loop: if the client disconnects, the SSE writer stops reading and the code
            // after the last yield never runs, but what the turn used still counts toward the session.
            if (usage is not null)
            {
                session.Usage.EndTurn(usage.Records);
                usage.Dispose();
                // A line for the admin's overview: where the turn came from and what it did, none of what was said.
                var finished = new TurnLogRecord(DateTimeOffset.UtcNow, session.Id, number, session.Identity,
                    session.Page?.Url, session.Page?.Focus, tools,
                    session.FromTheAdmin);
                log?.Write(finished);
            }

            // What the turn added to the history goes to the store before the turn's lock is let go, so the chat's
            // next message, even on another instance after a restart, finds it. A save that fails is logged and the
            // lock is let go all the same, so a store's refusal never leaves the chat busy.
            try
            {
                if (save is not null) await save.AppendAsync(session);
            }
            catch (Exception ex)
            {
                var notKept = new KeptTurnHoles(session.Id, session.Turns);
                AgentLogging.LoggerFactory.CreateLogger("LouisAgent.Api").Log(LogLevel.Error,
                    ApiLogMessage.TurnNotKept, notKept, exception: ex, tag: "API");
            }
            finally
            {
                session.EndTurn(turn);
            }
        }
    }

    /// <summary>
    /// The engine's answer to a typed command, given for whom the chat runs as, so /tools says of each tool what a turn
    /// of this chat would do with it; none when the words are for the model.
    /// </summary>
    private static async Task<string?> AnswerCommandAsync(AgentEngine engine, AgentSession session, string prompt,
        CancellationToken cancellationToken)
    {
        using var who = TurnIdentity.Use(session.Who);
        return await engine.HandleUserCommandAsync(prompt, engine.RecordsUsage ? session.Usage.Records : null,
            session.Conversation, cancellationToken: cancellationToken);
    }

    /// <summary>
    /// The skills the turn made, the ones waiting now that weren't before it, each as the event its card is drawn
    /// from, with what it does.
    /// </summary>
    private static async Task<IReadOnlyList<SseItem<string>>> DraftsOfAsync(AgentEngine engine, AgentSession session,
        IReadOnlySet<string> waitingBefore, ITurnStreamFormat stream, CancellationToken cancellationToken)
    {
        var items = new List<SseItem<string>>();
        foreach (string name in session.Conversation.DraftsAwaitingDecision.Except(waitingBefore))
        {
            var waiting = await engine.DraftWaitingAsync(name, cancellationToken);
            items.AddRange(stream.SkillDrafted(name, waiting?.Description, waiting?.Hash));
        }

        return items;
    }

    /// <summary>
    /// The budgets' warnings given since the last step: each one logged for the admin, and the visitor's own
    /// said in the chat.
    /// </summary>
    private static IEnumerable<SseItem<string>> WarningsOf(UsageScope usage, ITurnStreamFormat stream,
        AgentSession session)
    {
        foreach (var warning in usage.TakeWarnings())
        {
            TurnWarnings.Write(warning, session.Id);
            if (warning.ToTheVisitor) yield return stream.Warning(TurnWarnings.WordsOf(warning));
        }
    }
}
