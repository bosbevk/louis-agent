using System.Text.Json;
using LouisAgent.Abstractions.Logging;
using LouisAgent.Abstractions.Logging.Content;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Acp.Messages;
using LouisAgent.Acp.Messages.Holes.Log.Failures;
using LouisAgent.Acp.Messages.Holes.Log.Repository;
using LouisAgent.Acp.Messages.Holes.Log.Turns;
using LouisAgent.Acp.Paths;
using LouisAgent.Acp.Prompting;
using LouisAgent.Acp.Protocol;
using LouisAgent.Acp.Protocol.Prompts;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Usage.Records;
using Microsoft.Extensions.Logging;
using PromptFailedText = LouisAgent.Acp.Messages.Holes.UserText.PromptFailedHoles;

namespace LouisAgent.Acp.Turns;

/// <summary>
/// One <c>session/prompt</c>, handed over by the server: the repository the active file is in, the prompt built from
/// the blocks, a user command answered without the model or the turn streamed, its usage recorded, and the stop
/// reason.
/// </summary>
/// <param name="usageInChat">Agent:UsageInChat: add each turn's usage line to the chat after the answer.</param>
internal sealed class PromptHandler(
    AgentEngine agent,
    bool usageInChat,
    JsonRpcWriter writer,
    PromptBuilder prompts,
    GitRoots gitRoots,
    TurnRelay relay)
{
    private static readonly ILogger Log = AgentLogging.For<PromptHandler>();
    private const string Tag = "ACP";

    /// <summary>What the script runners and the git and dotnet packs read for the folder they work in.</summary>
    private const string WorkingDirectoryVariable = "AGENT_WORKING_DIRECTORY";

    /// <summary>How much of the prompt the log line shows.</summary>
    private const int PromptShown = 300;

    /// <summary>
    /// Runs one prompt's turn and answers it: how the turn stopped, cancelled when Rider cancelled it, or the failure
    /// as a protocol error. The session's turn is this one while it runs, so a new prompt can cancel it.
    /// </summary>
    public async Task HandleAsync(JsonElement? id, string sessionId, AcpSession session, JsonElement parameters,
        CancellationToken serverCancellationToken)
    {
        UseTheRepositoryOf(session, PromptBuilder.ResourceLinkPath(parameters));

        string prompt = prompts.Build(parameters);
        var raw = new RawParametersHoles(LogContent.Of(parameters.GetRawText()));
        Log.Log(LogLevel.Information, AcpLogMessage.RawParameters, raw, tag: Tag);
        var received = new PromptReceivedHoles(prompt.Length, LogContent.Of(prompt, cut: PromptShown));
        Log.Log(LogLevel.Information, AcpLogMessage.PromptReceived, received, tag: Tag);

        using var turnCancellation = CancellationTokenSource.CreateLinkedTokenSource(serverCancellationToken);
        BeginTurn(session, turnCancellation);
        try
        {
            await AnswerAsync(sessionId, session, prompt, turnCancellation.Token, serverCancellationToken);
            await writer.WriteResultAsync(id, PromptReply.Of(StopReason.EndTurn), serverCancellationToken);
        }
        catch (OperationCanceledException cancelled)
        {
            LogCancelled(cancelled);
            await writer.WriteResultAsync(id, PromptReply.Of(StopReason.Cancelled), serverCancellationToken);
        }
        catch (Exception failed)
        {
            var failure = new PromptFailedHoles(failed.GetType().Name, failed.Message);
            Log.Log(LogLevel.Error, AcpLogMessage.PromptFailed, failure, tag: Tag);
            var trace = new StackTraceHoles(failed.StackTrace);
            Log.Log(LogLevel.Error, AcpLogMessage.StackTrace, trace, tag: Tag);
            var told = new PromptFailedText(failed.GetType().Name, failed.Message);
            await writer.WriteErrorAsync(id, JsonRpcErrorCodes.InternalError,
                MessageText.Format(AcpUserText.PromptFailed, told), serverCancellationToken);
        }
        finally
        {
            EndTurn(session, turnCancellation);
        }
    }

    /// <summary>
    /// Sets the turn's tools to work in the git repository the active file is in; with no active file, or one outside
    /// a repository, they work where they were.
    /// </summary>
    private void UseTheRepositoryOf(AcpSession session, string? activeFile)
    {
        var linked = new ResourceLinkPathHoles(activeFile ?? "(null)");
        Log.Log(LogLevel.Information, AcpLogMessage.ResourceLinkPath, linked, tag: Tag);
        if (string.IsNullOrEmpty(activeFile))
        {
            Log.Log(LogLevel.Information, AcpLogMessage.NoResourceLink, tag: Tag);
            // With no active file there is no repository to work in, so the folder set for an earlier one is cleared.
            Environment.SetEnvironmentVariable(WorkingDirectoryVariable, null);
            return;
        }

        var searched = new SearchingGitRootHoles(activeFile);
        Log.Log(LogLevel.Information, AcpLogMessage.SearchingGitRoot, searched, tag: Tag);
        string gitRoot = gitRoots.Find(activeFile);
        var returned = new FindGitRootReturnedHoles(gitRoot ?? "(empty)");
        Log.Log(LogLevel.Information, AcpLogMessage.FindGitRootReturned, returned, tag: Tag);
        if (string.IsNullOrEmpty(gitRoot))
        {
            var none = new NoGitRootHoles(activeFile);
            Log.Log(LogLevel.Warning, AcpLogMessage.NoGitRoot, none, tag: Tag);
            return;
        }

        session.WorkingDirectory = gitRoot;
        var detected = new GitRootDetectedHoles(gitRoot);
        Log.Log(LogLevel.Information, AcpLogMessage.GitRootDetected, detected, tag: Tag);
        // The tools that run a process read this variable for the folder to run it in.
        Environment.SetEnvironmentVariable(WorkingDirectoryVariable, gitRoot);
        var set = new WorkingDirectorySetHoles(gitRoot);
        Log.Log(LogLevel.Information, AcpLogMessage.WorkingDirectorySet, set, tag: Tag);
    }

    /// <summary>
    /// The turn's answer, for the person at this machine: a typed command answered at once, never by the model, or the
    /// turn streamed with the answers given on Rider's cards, its usage recorded however it ends and added to the chat
    /// after a finished answer when the host says so.
    /// </summary>
    private async Task AnswerAsync(string sessionId, AcpSession session, string prompt, CancellationToken turn,
        CancellationToken server)
    {
        // Rider runs beside the server on this machine: the turn and every answer on its cards are the person's here.
        using var principal = TurnPrincipal.Use(TurnPrincipal.ForThisMachine());
        if (await agent.HandleUserCommandAsync(prompt, agent.RecordsUsage ? session.Usage.Records : null,
                session.Conversation, cancellationToken: turn) is { } commandReply)
        {
            await relay.MessageChunkAsync(sessionId, NewMessageId(), commandReply, server);
            return;
        }

        // Every model request of this turn is recorded in the usage ledger under this session and turn.
        using var usage = UsageScope.Begin(host: "acp", session: sessionId,
            turn: Interlocked.Increment(ref session.Turns));
        string? usageLine;
        try
        {
            await relay.StreamAsync(sessionId, session, prompt, turn, server);
        }
        finally
        {
            // A cancelled or failed turn still counts toward the session: its requests were charged.
            usageLine = session.Usage.EndTurn(usage.Records);
            LogUsage(usageLine);
        }

        // After a finished answer only: a cancelled turn's reply is "cancelled", with nothing added to it.
        if (usageInChat && usageLine is not null)
            await relay.MessageChunkAsync(sessionId, NewMessageId(), $"\n\n*{usageLine}*", server);
    }

    /// <summary>Logs the turn's usage line, when it has one.</summary>
    private static void LogUsage(string? usageLine)
    {
        if (usageLine is null) return;
        var line = new UsageLineHoles(usageLine);
        Log.Log(LogLevel.Information, AcpLogMessage.UsageLine, line, tag: Tag);
    }

    /// <summary>Logs a cancelled turn, and what lay under the cancellation when something did.</summary>
    private static void LogCancelled(OperationCanceledException cancelled)
    {
        var reason = new OperationCancelledHoles(cancelled.Message);
        Log.Log(LogLevel.Warning, AcpLogMessage.OperationCancelled, reason, tag: Tag);
        if (cancelled.InnerException is not { } inner) return;

        var under = new InnerExceptionHoles(inner.GetType().Name, inner.Message);
        Log.Log(LogLevel.Warning, AcpLogMessage.InnerException, under, tag: Tag);
        var trace = new StackTraceHoles(inner.StackTrace);
        Log.Log(LogLevel.Warning, AcpLogMessage.StackTrace, trace, tag: Tag);
    }

    /// <summary>
    /// Makes this the session's turn, cancelling the one before, in one step under the session's lock.
    /// </summary>
    private static void BeginTurn(AcpSession session, CancellationTokenSource turn)
    {
        lock (session.SyncRoot)
        {
            session.ActiveTurn?.Cancel();
            session.ActiveTurn = turn;
        }
    }

    /// <summary>Lets the session's turn go, unless a newer prompt already took its place.</summary>
    private static void EndTurn(AcpSession session, CancellationTokenSource turn)
    {
        lock (session.SyncRoot)
        {
            if (ReferenceEquals(session.ActiveTurn, turn)) session.ActiveTurn = null;
        }
    }

    /// <summary>A new id for a message chunk sent to the chat.</summary>
    private static string NewMessageId() => $"msg_{Guid.NewGuid():N}";
}
