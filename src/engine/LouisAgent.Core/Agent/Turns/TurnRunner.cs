using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Agent.Approvals.Answers;
using LouisAgent.Core.Agent.Approvals.Questions;
using LouisAgent.Core.Agent.Audit.Authority;
using LouisAgent.Core.Agent.Audit.Decisions;
using LouisAgent.Core.Delegation;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using LouisAgent.Abstractions.Logging;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Agent.Messages;
using LouisAgent.Core.Agent.Messages.Holes;
using LouisAgent.Core.Agent.Tools;
using LouisAgent.Core.Agent.Turns.Ending;
using LouisAgent.Core.Llm.ToolChoice;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Llm.Thinking;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Telemetry;
using LouisAgent.Core.Usage.Records;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Core.Agent.Turns;

/// <summary>
/// One chat turn: the conversation started and added to, the prompt sent on the pipeline, the reply read whole or
/// streamed, and a reply cut off by the output limit continued. Each turn is one span, named for the agent.
/// </summary>
/// <param name="systemPrompt">The system prompt a new conversation opens with.</param>
/// <param name="thinking">Reasoning effort for each turn; null disables thinking.</param>
/// <param name="agentName">
/// The agent a trace names the turn for, and the audit record does too when the turn runs as no identity.
/// </param>
/// <param name="staleThinking">
/// The provider's way with a chat resumed on moved tools: what its saved turns send, and each of its requests.
/// </param>
/// <param name="approvals">
/// The host's rule for which tools run, are asked about first or every time, or are refused; none runs every tool.
/// </param>
/// <param name="turns">
/// The turn's limits: the answer's length, room for a sizeable file in one tool call, larger ones written in chunks;
/// and how often a cut-off answer is carried on, or an answer asked for its ending tool, before the turn gives up.
/// </param>
/// <param name="owedChoice">
/// How this model is asked for the tool its answer owes: made to call it, or left to choose.
/// </param>
internal sealed class TurnRunner(
    IChatClient chatClient,
    ToolRegistry registry,
    string systemPrompt,
    ReasoningEffort? thinking,
    bool supportsTools,
    string agentName,
    IStaleThinking staleThinking,
    IApprovalPolicy? approvals,
    TurnLimits turns,
    IOwedToolChoice owedChoice)
{
    /// <summary>The turn's own lines: a reply cut off by the output limit.</summary>
    private static readonly ILogger Log = AgentLogging.For<TurnRunner>();

    /// <summary>
    /// Puts each request for approval on the record before the person is shown it, and each answer before what it
    /// allows runs.
    /// </summary>
    private readonly TurnDecisions _decisions = new(registry);

    /// <summary>What a model without tools is told, as the conversation's second system message.</summary>
    internal static string NoToolsNotice => MessageText.Format(AgentToolMessage.NoToolsNotice);

    /// <summary>What the model is asked after its reply was cut off.</summary>
    internal static string ContinueAfterCutOffMessage => MessageText.Format(AgentToolMessage.ContinueAfterCutOff);

    /// <summary>
    /// A new chat, opening with the system prompt, and the no-tools notice when the model takes none.
    /// </summary>
    public Conversation NewConversation() => new(Opening(systemPrompt));

    /// <summary>
    /// A saved chat brought back: its saved system prompt, and today's tools, knowing whether they moved since.
    /// </summary>
    public Conversation ResumedConversation(string savedPrompt, IReadOnlyCollection<ToolsFingerprint>? savedTools)
    {
        var conversation = new Conversation(Opening(savedPrompt));
        if (supportsTools) conversation.ResumeOn(registry.Live, name => registry.Contains(name), savedTools);
        return conversation;
    }

    /// <summary>
    /// A chat's opening messages: the system prompt, and the no-tools notice when the model takes none.
    /// </summary>
    private List<ChatMessage> Opening(string prompt)
    {
        var opening = new List<ChatMessage> { new(ChatRole.System, prompt) };
        if (!supportsTools) opening.Add(new ChatMessage(ChatRole.System, NoToolsNotice));
        return opening;
    }

    /// <summary>
    /// Runs one prompt and gives the reply whole, its tool calls run and recorded in <paramref name="conversation"/>
    /// with the answer. A reply that fails or is stopped keeps nothing there, the tool calls that ran included.
    /// </summary>
    public async Task<string> ProcessAsync(Conversation conversation, string userInput,
        CancellationToken cancellationToken = default)
    {
        // A whole set of answers goes on first, as its own turn; the person's words are the turn after it.
        string answered = conversation.Answers.IsWhole(conversation.Messages)
            ? await ProcessTurnAsync(conversation, [conversation.Answers.Take(conversation.Messages)],
                cancellationToken)
            : string.Empty;
        return answered + await ProcessTurnAsync(conversation, conversation.MessagesFor(userInput), cancellationToken);
    }

    /// <summary>One turn, opened by the messages it sends, its reply read whole.</summary>
    private async Task<string> ProcessTurnAsync(Conversation conversation, IReadOnlyList<ChatMessage> opening,
        CancellationToken cancellationToken)
    {
        // The turn's span holds the tool loop's; a failure is recorded on it and still reaches the host.
        using var span = TurnSpans.Start(agentName);
        try
        {
            ChatOptions chatOptions = Begin(conversation, opening);
            // The list the turn opens with, which decides the questions that go without the mark.
            AITool[] gated = [.. chatOptions.Tools ?? []];
            // The loop's final request puts back these tools, the conversation's, never the engine's live list.
            using var tools = TurnTools.Begin(conversation.Tools ?? [], conversation,
                TurnAuthority.Of(agentName, approvals, conversation.Answers.Given.Fresh));
            // The person's answers are on the record before the model is asked or any call they approve runs.
            await _decisions.AnsweredAsync(conversation.Answers.Given, tools, cancellationToken);
            ChatResponse response = await chatClient.GetResponseAsync(ToolLoopHistory.From(conversation.Messages),
                chatOptions, cancellationToken);

            // Each request for approval is on the record before the chat keeps it, so one the record can't take
            // stops the turn with the request never kept or shown.
            List<AIContent> contents = [.. response.Messages.SelectMany(message => message.Contents)];
            await RecordAskedAsync(contents, gated, cancellationToken);

            // Includes assistant tool-call and tool-result messages so follow-up turns keep their context.
            conversation.AddRange(response.Messages);
            if (ShownReport.In(contents) is not { } report) return response.Text;

            conversation.Add(new ChatMessage(ChatRole.Assistant, report));
            return response.Text + report;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            TurnSpans.Fail(span, ex);
            throw;
        }
    }

    /// <summary>
    /// Streaming form of <see cref="ProcessAsync"/>: yields text as the model writes it, each tool call as it is made
    /// (<see cref="FunctionCallContent"/>) and its outcome (<see cref="FunctionResultContent"/>). Once the stream ends,
    /// <paramref name="conversation"/> holds the whole reply, or of one that ended early its tool calls, each with a
    /// result. A whole set of answers left waiting is the engine's to send on first, before the person's words here.
    /// </summary>
    public IAsyncEnumerable<ChatResponseUpdate> StreamAsync(Conversation conversation, string userInput,
        CancellationToken cancellationToken = default) =>
        StreamTurnAsync(conversation, () => conversation.MessagesFor(userInput), userInput, cancellationToken);

    /// <summary>
    /// The turn the person's answers to the chat's requests for approval send, taken from the chat's kept answers,
    /// streamed as a prompt's turn is.
    /// </summary>
    public IAsyncEnumerable<ChatResponseUpdate> StreamAnswersAsync(Conversation conversation, ChatMessage answers,
        CancellationToken cancellationToken = default) =>
        StreamTurnAsync(conversation, () => [answers], string.Empty, cancellationToken);

    /// <summary>
    /// One streamed turn, opened by the messages it sends, made as the stream starts; the person's words, when they
    /// typed any, say whether they asked to stop.
    /// </summary>
    private async IAsyncEnumerable<ChatResponseUpdate> StreamTurnAsync(Conversation conversation,
        Func<IReadOnlyList<ChatMessage>> opening, string userInput,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        using var span = TurnSpans.Start(agentName);
        ChatOptions turnOptions = Begin(conversation, opening());
        // The list the turn opens with, which decides the questions that go without the mark.
        AITool[] gated = [.. turnOptions.Tools ?? []];
        ChatOptions chatOptions = turnOptions;
        using var tools = TurnTools.Begin(conversation.Tools ?? [], conversation,
            TurnAuthority.Of(agentName, approvals, conversation.Answers.Given.Fresh));
        await AnsweredAsync(conversation, tools, span, cancellationToken);
        var ending = new OwedEnding(owedChoice, tools, turns.EndingAsks, span);
        for (int continuation = 0; ; continuation++)
        {
            // Opened before the stream, so it closes after it: whatever ends the turn early, the reply keeps what ran.
            using var reply = new StreamedReply(conversation);
            // Read by hand: C# allows no yield inside a try with a catch, and the catch records a failure on the span.
            await using var stream = chatClient
                .GetStreamingResponseAsync(ToolLoopHistory.From(conversation.Messages), chatOptions, cancellationToken)
                .GetAsyncEnumerator(cancellationToken);
            while (await NextAsync(stream, span, tools, gated, cancellationToken))
            {
                reply.Add(stream.Current);
                yield return stream.Current;
            }

            // The turn ended on a subagent's report: it's shown as it is, and no request is made to retype it. The
            // chat has the whole reply first, the report in it, so a client that leaves at the report loses nothing.
            ChatResponseUpdate? shown = null;
            if (ShownReport.In([.. reply.Updates.SelectMany(update => update.Contents)]) is { } report)
            {
                shown = new ChatResponseUpdate(ChatRole.Assistant, report) { MessageId = Guid.NewGuid().ToString() };
                reply.Add(shown);
            }

            reply.Complete();
            if (shown is not null) yield return shown;

            // An identity whose answers end with a tool (the guide's choices) is asked for it while it is missing, and
            // the turn fails once the asks are spent. A whole answer that owes none ends the turn.
            string? owed = reply.IsCutOff ? null : OwedEnding.Owed(reply.Updates, chatOptions, userInput);
            if (!reply.IsCutOff && owed is null) yield break;

            if (owed is not null)
            {
                chatOptions = ending.Ask(conversation, turnOptions, owed);
                continue;
            }

            if (continuation >= turns.CutOffContinuations) yield break;

            var outputLimit = new ReplyCutOffHoles(turns.OutputTokens);
            Log.Log(LogLevel.Warning, AgentLogMessage.ReplyCutOff, outputLimit);
            ToolCallRecords.TruncatedToolCall("(streamed reply)", string.Empty, turns.OutputTokens);
            conversation.Add(new ChatMessage(ChatRole.User, ContinueAfterCutOffMessage));
            // The rest of this turn's requests exist only because of the cut-off; the host's scope says so.
            if (UsageScope.Current is { } scope) scope.Purpose = UsagePurpose.Continue;
        }
    }

    /// <summary>
    /// Moves the stream on with the turn's span and tools current, each request for approval in the next update on
    /// the record before the update is handed on, and records a failure on the span before it reaches the host.
    /// </summary>
    /// <param name="stream">The reply, read one update at a time.</param>
    /// <param name="span">The turn's span; none when nothing traces it.</param>
    /// <param name="tools">The turn's scope, over the tools as the chat keeps them.</param>
    /// <param name="gated">The same tools as the host's policy left them when the turn opened.</param>
    /// <param name="cancellationToken">Stops the wait for the next update.</param>
    private async ValueTask<bool> NextAsync(IAsyncEnumerator<ChatResponseUpdate> stream, Activity? span,
        TurnTools tools, AITool[] gated, CancellationToken cancellationToken)
    {
        Resume(span);
        tools.Resume();
        try
        {
            if (!await stream.MoveNextAsync()) return false;
            await RecordAskedAsync(stream.Current.Contents, gated, cancellationToken);
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            TurnSpans.Fail(span, ex);
            throw;
        }
    }

    /// <summary>
    /// Puts each request for approval among these contents on the record, marked first when a yes to it counts once, so
    /// nobody is ever shown one without its mark.
    /// </summary>
    private Task RecordAskedAsync(IList<AIContent> contents, AITool[] gated, CancellationToken cancellationToken)
    {
        AskedEachTime.Mark(contents, gated);
        return _decisions.AskedAsync(contents, cancellationToken);
    }

    /// <summary>
    /// Puts the person's answers the streamed turn opened with on the record before the model is asked or any call
    /// they approve runs, and records a failure on the span before it reaches the host.
    /// </summary>
    private async Task AnsweredAsync(Conversation conversation, TurnTools tools, Activity? span,
        CancellationToken cancellationToken)
    {
        try
        {
            await _decisions.AnsweredAsync(conversation.Answers.Given, tools, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            TurnSpans.Fail(span, ex);
            throw;
        }
    }

    /// <summary>
    /// Makes the turn's span current again: an async iterator gets its caller's context back after every
    /// <c>yield</c>, so without this the tool loop's next span would open outside the turn.
    /// </summary>
    private static void Resume(Activity? span)
    {
        if (span is not null && Activity.Current != span && !span.IsStopped) Activity.Current = span;
    }

    /// <summary>
    /// Starts a turn: the messages it sends added, and the request's options (the output limit, thinking, the
    /// conversation's tools). Nothing already sent is changed, the system prompt included.
    /// </summary>
    private ChatOptions Begin(Conversation conversation, IReadOnlyList<ChatMessage> opening)
    {
        conversation.OpenTurn(opening);

        var chatOptions = new ChatOptions { MaxOutputTokens = turns.OutputTokens };
        if (thinking is { } effort)
            chatOptions.Reasoning = new ReasoningOptions
            {
                Effort = effort,
                Output = ReasoningOutput.Full
            };
        if (supportsTools)
        {
            // The chat's own copy, taken at its first turn: a change to the engine's tools reaches the next chat.
            var frozen = conversation.FreezeTools(registry.Live, name => registry.Contains(name));
            // The host's rule for this chat's identity, each turn: a tool it asks about stops the loop before it runs.
            chatOptions.Tools = approvals is null
                ? [.. frozen]
                : [.. ToolGate.Gate(frozen, approvals, TurnIdentity.Current)];
            chatOptions.ToolMode = ChatToolMode.Auto;
        }

        // A chat brought back on tools a release moved: the provider says how its requests carry the old thinking.
        return conversation.ToolsChangedSinceSaved ? staleThinking.Prepare(chatOptions) : chatOptions;
    }
}
