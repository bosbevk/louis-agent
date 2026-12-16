using LouisAgent.Core.Agent.Turns.Guards;
using LouisAgent.Core.Llm.Replay;
using LouisAgent.Core.Llm.UsageMapping;
using LouisAgent.Core.Sessions.Replay.Store;
using LouisAgent.Core.Usage.Budgets;
using LouisAgent.Core.Usage.Records;
using LouisAgent.Core.Usage.Sinks;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Agent.Turns;

/// <summary>
/// The chat client a turn runs on: the middleware in its order, the one place to read when a request looks wrong.
/// Outermost first: the tool loop with the guards, the tools kept on the final request, the turn's budgets asked,
/// usage recorded (inside the tool loop, so each round is its own request and record), truncated tool calls marked,
/// the request traced, then, innermost and next to the provider, the model's recorded answers where the process keeps
/// a store (<see cref="ModelReplayChatClient"/>): below the marking, so a replayed cut-off answer is marked again as
/// the live one was, and below the tracing, so a hit is still a <c>chat</c> span. The summaries' client
/// (<see cref="BuildSummaryClient"/>) skips the pipeline: the provider's client, replayed, traced and recorded the same
/// way, with the principles put first, and a tool's model (<see cref="BuildToolClient"/>) is the summaries' client with
/// its own purpose.
/// </summary>
internal static class ChatPipeline
{
    /// <summary>Builds the turn's client, its middleware in the order above.</summary>
    /// <param name="concurrentToolCalls">
    /// Run a round's tool calls at once; only for toolsets that allow it.
    /// </param>
    /// <param name="toolRounds">
    /// How many rounds of tool calls a message may run: the tool loop's own, and the turns that go on by themselves
    /// after a call approved for the chat.
    /// </param>
    public static IChatClient Build(IChatClient chatClient, ToolCallGuards guards, IUsageSink? usageSink,
        IUsageMapper? usageMapper, bool concurrentToolCalls, int toolRounds,
        ReplayStore? replay = null)
    {
        var pipeline = new ChatClientBuilder(chatClient)
            .UseFunctionInvocation(configure: c =>
            {
                c.MaximumIterationsPerRequest = toolRounds;
                // The rounds alone end the loop, so a tool that keeps failing still leaves the model to answer. One
                // more than the rounds, since an approved call that fails is counted before the first of them, held
                // at the largest number so the highest setting can't wrap.
                c.MaximumConsecutiveErrorsPerRequest = Math.Min(toolRounds, int.MaxValue - 1) + 1;
                // A round's calls at once, for an engine whose toolsets all allow it
                // (ToolsetCatalog.RunsInParallel).
                c.AllowConcurrentInvocation = concurrentToolCalls;
                c.FunctionInvoker = guards.InvokeAsync;
                // Lets the model see why a call failed (e.g. a missing argument) instead of a generic failure.
                c.IncludeDetailedErrors = true;
            })
            .Use(guards.KeepToolsOnFinalRequestAsync, guards.KeepToolsOnFinalRequestStreamingAsync)
            // Each round is checked against the turn's budgets before it is sent; a refused one is never
            // recorded, since it never reached the model.
            .Use(inner => new BudgetCheckingChatClient(inner));
        // Inside the tool loop, so each round is its own request and record; outside it would see one call per turn.
        if (usageSink is not null)
            pipeline.Use(inner => new UsageRecordingChatClient(inner, usageSink, mapper: usageMapper));
        return pipeline
            .Use(ToolCallGuards.MarkTruncatedToolCallsAsync, ToolCallGuards.MarkTruncatedToolCallsStreamingAsync)
            // Innermost: the span is the request the provider got and its answer, and its duration the provider's
            // alone.
            .UseOpenTelemetry(configure: WithoutContent)
            .Use(inner => replay is null ? inner : new ModelReplayChatClient(inner, replay))
            .Build();
    }

    /// <summary>
    /// Summaries call the model directly, outside the tool loop, so they are traced and recorded by their own layers;
    /// the span is a child of the call it summarises.
    /// </summary>
    public static IChatClient BuildSummaryClient(IChatClient chatClient, IUsageSink? usageSink,
        IUsageMapper? usageMapper, ReplayStore? replay = null)
    {
        // A summary is a model request too: replayed with the rest, or a free replay would pay for its summaries.
        var traced = new ChatClientBuilder(chatClient).UseOpenTelemetry(configure: WithoutContent)
            .Use(inner => replay is null ? inner : new ModelReplayChatClient(inner, replay)).Build();
        var recorded = usageSink is null
            ? traced
            : new UsageRecordingChatClient(traced, usageSink, mapper: usageMapper);
        // A summary or a tool's model spends too, so it is checked against the turn's budgets first. Outermost, every
        // request reads the principles first, so the replay and the ledger see the request the model gets.
        return new PrinciplesFirstChatClient(new BudgetCheckingChatClient(recorded));
    }

    /// <summary>
    /// A model a pack's tool was given: the summaries' layers, and over them a scope whose purpose is
    /// <c>tool</c>, so its ledger row is the tool's and keeps the turn it ran in.
    /// </summary>
    public static IChatClient BuildToolClient(IChatClient chatClient, IUsageSink? usageSink,
        IUsageMapper? usageMapper, ReplayStore? replay = null) =>
        new UsagePurposeChatClient(BuildSummaryClient(chatClient, usageSink, usageMapper, replay), UsagePurpose.Tool);

    // The default turns on when an operator sets OTEL_INSTRUMENTATION_GENAI_CAPTURE_MESSAGE_CONTENT=true, and a span
    // would then carry a user's words (POPIA). Set explicitly, so no environment can put the conversation in a trace.
    private static void WithoutContent(OpenTelemetryChatClient client) => client.EnableSensitiveData = false;
}
