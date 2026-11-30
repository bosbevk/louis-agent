using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Agent.Approvals.Answers;
using LouisAgent.Core.Delegation;
using LouisAgent.Core.Delegation.Agents;
using LouisAgent.Composition.Logging;
using LouisAgent.Composition.Messages;
using LouisAgent.Composition.Sessions;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using LouisAgent.Core.Agent.Messages;
using LouisAgent.Core.Agent.Messages.Holes;
using LouisAgent.Core.Agent.Tools;
using LouisAgent.Core.Llm.Providers;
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
/// <param name="agentName">The agent a trace names the turn for.</param>
/// <param name="staleThinking">
/// The provider's way with a chat resumed on moved tools: what its saved turns send, and each of its requests.
/// </param>
/// <param name="approvals">
/// The host's rule for which tools run, are asked about first or are refused; none runs every tool.
/// </param>
internal sealed class TurnRunner(
    IChatClient chatClient,
    ToolRegistry registry,
    string systemPrompt,
    ReasoningEffort? thinking,
    bool supportsTools,
    string agentName,
    IStaleThinking staleThinking,
    IApprovalPolicy? approvals)
{
    /// <summary>The turn's own lines: a reply cut off by the output limit.</summary>
    private static readonly ILogger Log = AgentLogging.For<TurnRunner>();

    /// <summary>
    /// Room for a sizeable file in one tool call; larger files are written in chunks (see default.md).
    /// </summary>
    internal const int MaxOutputTokens = LlmLimits.MaxOutputTokens;

    /// <summary>How many times a cut-off reply is continued before the turn gives up.</summary>
    private const int MaxCutOffContinuations = 3;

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
    public Conversation ResumedConversation(string savedPrompt, ToolsFingerprint? savedTools)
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
    /// Processes one prompt without writing to the console, allowing protocol adapters to control how the response is
    /// transported. Tool calls made by the model are executed and recorded in <paramref name="conversation"/> along
    /// with the final answer.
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
            // The loop's final request puts back these tools, the conversation's, never the engine's live list.
            using var tools = TurnTools.Begin(conversation.Tools ?? [], conversation);
            ChatResponse response = await chatClient.GetResponseAsync(ToolLoopHistory.From(conversation.Messages),
                chatOptions, cancellationToken);

            // Includes assistant tool-call and tool-result messages so follow-up turns keep their context.
            conversation.AddRange(response.Messages);
            if (ShownReport.In([.. response.Messages.SelectMany(message => message.Contents)]) is not { } report)
                return response.Text;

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
    /// (<see cref="FunctionCallContent"/>) and its outcome (<see cref="FunctionResultContent"/>). The completed turn is
    /// recorded in <paramref name="conversation"/> once the stream ends.
    /// </summary>
    public async IAsyncEnumerable<ChatResponseUpdate> StreamAsync(Conversation conversation, string userInput,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        // A whole set of answers goes on first, as its own turn; the person's words are the turn after it.
        if (conversation.Answers.IsWhole(conversation.Messages))
            await foreach (var update in StreamAnswersAsync(conversation,
                               conversation.Answers.Take(conversation.Messages), cancellationToken))
                yield return update;
        await foreach (var update in StreamTurnAsync(conversation, () => conversation.MessagesFor(userInput),
                           userInput, cancellationToken))
            yield return update;
    }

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
        ChatOptions chatOptions = Begin(conversation, opening());
        using var tools = TurnTools.Begin(conversation.Tools ?? [], conversation);
        bool owedAsked = false;
        for (int continuation = 0; ; continuation++)
        {
            var updates = new List<ChatResponseUpdate>();
            // Read by hand: C# allows no yield inside a try with a catch, and the catch records a failure on the span.
            await using var stream = chatClient
                .GetStreamingResponseAsync(ToolLoopHistory.From(conversation.Messages), chatOptions, cancellationToken)
                .GetAsyncEnumerator(cancellationToken);
            while (await NextAsync(stream, span, tools))
            {
                updates.Add(stream.Current);
                yield return stream.Current;
            }

            // The turn ended on a subagent's report: it's shown as it is, and no request is made to retype it.
            if (ShownReport.In([.. updates.SelectMany(update => update.Contents)]) is { } report)
            {
                var shown = new ChatResponseUpdate(ChatRole.Assistant, report)
                {
                    MessageId = Guid.NewGuid().ToString()
                };
                updates.Add(shown);
                yield return shown;
            }

            conversation.AddMessages(updates);

            // When streaming, a tool call cut off by the output limit is dropped entirely, so the turn would just stop.
            bool cutOff = updates.LastOrDefault(u => u.FinishReason is not null)?.FinishReason ==
                          ChatFinishReason.Length;
            if (!cutOff)
            {
                // An identity whose answers end with a tool (the guide's choices) gets it once, if missing.
                if (owedAsked || OwedTool(updates, chatOptions, userInput) is not { } owed) yield break;
                owedAsked = true;
                // A request must end with the user's message (no prefill), so a notice asks for it, as after a cut-off.
                var owedTool = new EndWithToolHoles(owed);
                conversation.Add(new ChatMessage(ChatRole.User,
                    MessageText.Format(AgentToolMessage.EndWithTool, owedTool)));
                chatOptions = Requiring(chatOptions, owed);
                continue;
            }

            if (continuation >= MaxCutOffContinuations) yield break;

            var outputLimit = new ReplyCutOffHoles(MaxOutputTokens);
            Log.Log(LogLevel.Warning, AgentLogMessage.ReplyCutOff, outputLimit);
            ToolCallRecords.TruncatedToolCall("(streamed reply)", string.Empty, MaxOutputTokens);
            conversation.Add(new ChatMessage(ChatRole.User, ContinueAfterCutOffMessage));
            // The rest of this turn's requests exist only because of the cut-off; the host's scope says so.
            if (UsageScope.Current is { } scope) scope.Purpose = UsagePurpose.Continue;
        }
    }

    /// <summary>
    /// The tool the running identity ends each answer with, when this answer didn't call it and the turn has it; none
    /// otherwise.
    /// </summary>
    private static string? OwedTool(List<ChatResponseUpdate> updates, ChatOptions options, string userInput)
    {
        if (TurnIdentity.Current?.EndsEachAnswerWith is not { } tool) return null;
        // The person said stop: the answer says goodbye and owes nothing.
        if (TurnEnding.Stopped(userInput, TurnIdentity.Current.StopsOn)) return null;
        var answer = updates.SelectMany(u => u.Contents).ToList();
        var calls = answer.OfType<FunctionCallContent>().ToList();
        if (calls.Any(call => call.Name == tool)) return null;
        // An answer that ended the turn with another tool, such as a form, is closed: nothing beside it.
        if (TurnEnding.Ended(answer, options.Tools)) return null;
        // An answer that asked another agent owes nothing: that agent may be waiting for the person.
        if (calls.Any(call => call.Name == nameof(AskAgentTools.AskAgent))) return null;
        return options.Tools?.Any(t => t.Name == tool) == true ? tool : null;
    }

    /// <summary>
    /// The turn's options with the owed tool required and thinking off, since a model can't think and be made to call
    /// one tool in the same request; the tool ends the turn.
    /// </summary>
    private static ChatOptions Requiring(ChatOptions options, string tool)
    {
        var required = options.Clone();
        required.ToolMode = ChatToolMode.RequireSpecific(tool);
        required.Reasoning = null;
        return required;
    }

    /// <summary>
    /// Moves the stream on with the turn's span and tools current, and records a failure on the span before it
    /// reaches the host.
    /// </summary>
    private static async ValueTask<bool> NextAsync(IAsyncEnumerator<ChatResponseUpdate> stream, Activity? span,
        TurnTools tools)
    {
        Resume(span);
        tools.Resume();
        try
        {
            return await stream.MoveNextAsync();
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
        conversation.AddRange(opening);

        var chatOptions = new ChatOptions { MaxOutputTokens = MaxOutputTokens };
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
