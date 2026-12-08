using LouisAgent.Core.Agent.Tools;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Agent.Turns;
using LouisAgent.Core.Agent.Turns.Guards;
using LouisAgent.Core.Audit.Hashing;
using LouisAgent.Testing;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Agent.Approvals.Proof;

/// <summary>
/// The proof's pieces: a tool that needs approval and one that doesn't, each counting its runs and keeping the
/// arguments it was given; the engine's real pipeline over a scripted model; and a turn read the way the engine reads
/// one, streamed.
/// </summary>
internal sealed class ApprovalScript
{
    /// <summary>The guarded tool's name.</summary>
    public const string Pay = "Pay";

    /// <summary>The plain tool's name.</summary>
    public const string Read = "Read";

    /// <summary>The amounts the guarded tool was run with, in order.</summary>
    public List<int> Paid { get; } = [];

    /// <summary>How often the plain tool ran.</summary>
    public int Reads { get; private set; }

    /// <summary>A tool that needs approval before it runs: it pays the amount it is given.</summary>
    public AIFunction Guarded => new ApprovalRequiredAIFunction(AIFunctionFactory.Create((int amount) =>
    {
        Paid.Add(amount);
        return $"paid {amount}";
    }, Pay));

    /// <summary>A tool that needs no approval: it only reads.</summary>
    public AIFunction Plain => AIFunctionFactory.Create(() =>
    {
        Reads++;
        return "read";
    }, Read);

    /// <summary>
    /// The engine's turn client over the model: the tool loop, our invoker and the rest of the layers.
    /// </summary>
    public static IChatClient PipelineOver(IChatClient model, bool concurrent) =>
        ChatPipeline.Build(model,
            new ToolCallGuards(new ToolRegistry(InMemoryAuditSink.Shared, AuditHashKey.Process, new HostLimits()),
                new FakeChatClient(),
                new EngineLimits()),
            usageSink: null, usageMapper: null, concurrentToolCalls: concurrent,
            toolRounds: new TurnLimits().ToolRounds);

    /// <summary>The model's answer that calls a tool with these arguments, under this call's id.</summary>
    public static ChatResponse Calls(params FunctionCallContent[] calls) =>
        new(new ChatMessage(ChatRole.Assistant, [.. calls]));

    /// <summary>A call to the guarded tool for this amount.</summary>
    public static FunctionCallContent PayCall(string id, int amount) =>
        new(id, Pay, new Dictionary<string, object?> { ["amount"] = amount });

    /// <summary>A call to the plain tool.</summary>
    public static FunctionCallContent ReadCall(string id) => new(id, Read);

    /// <summary>The model's last answer, in words.</summary>
    public static ChatResponse Says(string text) => new(new ChatMessage(ChatRole.Assistant, text));

    /// <summary>One turn over the history, streamed as the engine streams it, then gathered.</summary>
    public static async Task<ChatResponse> TurnAsync(IChatClient client, IList<ChatMessage> history,
        IList<AITool> tools, CancellationToken cancellationToken = default) =>
        await client.GetStreamingResponseAsync(history, new ChatOptions { Tools = tools }, cancellationToken)
            .ToChatResponseAsync(cancellationToken);

    /// <summary>The approval requests a turn handed back.</summary>
    public static List<ToolApprovalRequestContent> RequestsIn(ChatResponse response) =>
        [.. response.Messages.SelectMany(message => message.Contents).OfType<ToolApprovalRequestContent>()];
}
