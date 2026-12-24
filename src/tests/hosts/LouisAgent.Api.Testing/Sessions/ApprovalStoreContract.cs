using LouisAgent.Abstractions.Sessions;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Api.Sessions.Opening;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Api.Sessions.Store;
using LouisAgent.Api.Sessions.Store.Records;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Agent.Approvals.Questions;
using LouisAgent.Core.Agent.Tools;
using LouisAgent.Core.Prompting.Providers;
using LouisAgent.Core.Usage.Records;
using LouisAgent.SessionStream.Wire.Requests.Approvals;
using LouisAgent.Testing;
using Microsoft.Extensions.AI;
using DescriptionAttribute = System.ComponentModel.DescriptionAttribute;

namespace LouisAgent.Api.Testing.Sessions;

/// <summary>
/// What a session store keeps of an approval, in a chat saved and loaded back as a restart would: the call the person
/// approved for this chat, and the mark on a question that is asked every time. Each check is run on each store by its
/// own fixture, as <see cref="SessionStoreContract"/>'s are.
/// </summary>
internal static class ApprovalStoreContract
{
    /// <summary>When the chat in the check opens.</summary>
    private static readonly DateTimeOffset Opened = new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);

    /// <summary>A destructive tool that keeps the amounts it paid.</summary>
    private sealed class PayTools
    {
        /// <summary>The amounts paid, in order.</summary>
        internal List<int> Paid { get; } = [];

        /// <summary>Pays the amount.</summary>
        [Description("Pays an amount.")]
        [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
        public string Pay([Description("The amount.")] int amount)
        {
            Paid.Add(amount);
            return $"paid {amount}";
        }
    }

    /// <summary>A host's own policy that asks about every tool, every time.</summary>
    private sealed class AsksEachTime : IApprovalPolicy
    {
        /// <summary>The one answer, whatever the tool.</summary>
        public ToolApproval Decide(ToolEffect effect, string tool, TurnIdentity? identity) => ToolApproval.AskEachTime;
    }

    /// <summary>
    /// A call approved for this chat, saved in the store and loaded back, runs unasked in the chat brought back.
    /// </summary>
    public static async Task ACallApprovedForThisChat_IsRememberedFromTheStore(ISessionStore store)
    {
        var tools = new PayTools();
        var engine = Engine(tools, AskBeforeDestructive.Instance, Pays(5), Says(), Pays(5), Says());
        var chat = engine.StartConversation();
        var asked = await StreamAsync(engine.StreamPromptAsync(chat, "pay 5"));
        engine.AnswerApproval(chat, RequestsIn(asked).Single().RequestId, ApprovalChoice.ApprovedForThisChat);
        await StreamAsync(engine.StreamAnswersAsync(chat));

        var restored = await SaveAndLoadAsync(store, engine, chat);
        var again = await StreamAsync(engine.StreamPromptAsync(restored, "again"));

        Assert.Multiple(() =>
        {
            Assert.That(RequestsIn(again), Is.Empty, "the chat brought back from the store forgot the approval");
            Assert.That(tools.Paid, Is.EqualTo(new[] { 5, 5 }));
        });
    }

    /// <summary>
    /// A question the policy asks every time, saved in the store while it waits and loaded back, still says so in the
    /// chat brought back, so a restart can't turn it into one that takes a yes for the whole chat.
    /// </summary>
    public static async Task AQuestionAskedEachTime_KeepsItsMarkInTheStore(ISessionStore store)
    {
        var engine = Engine(new PayTools(), new AsksEachTime(), Pays(5));
        var chat = engine.StartConversation();
        await StreamAsync(engine.StreamPromptAsync(chat, "pay 5"));

        var restored = await SaveAndLoadAsync(store, engine, chat);

        var waiting = restored.Messages.SelectMany(message => message.Contents).OfType<ToolApprovalRequestContent>();
        Assert.That(waiting.Select(AskedEachTime.On), Is.EqualTo(new[] { true }),
            "the question came back from the store without its mark");
    }

    /// <summary>An engine with the paying tool, under the policy, its model following this script.</summary>
    private static AgentEngine Engine(PayTools tools, IApprovalPolicy policy,
        params Func<IList<ChatMessage>, ChatResponse>[] script) =>
        AgentEngine
            .CreateBuilder(new CompositeSkillProvider(), new FakeChatClient(script), TestPaths.Agent(),
                new EngineLimits())
            .WithToolsets([tools]).WithApprovals(policy).WithAudit(InMemoryAuditSink.Shared).Build();

    /// <summary>The chat kept as the API keeps one, then read back as a restart reads it.</summary>
    private static async Task<Conversation> SaveAndLoadAsync(ISessionStore store, AgentEngine engine,
        Conversation chat)
    {
        var opening = new StoredSession("sess_approved", new SessionRequest([], UsageTags.None), Opened,
            chat.Messages[0].Text, null, null);
        await store.SaveOpeningAsync(opening);
        var turn = new StoredTurn(1, Opened, [.. chat.Messages.Skip(1)], new Dictionary<string, string>(),
            new ToolsFingerprint("3f9c0a1b"));
        await store.AppendTurnAsync("sess_approved", turn);

        var saved = (await store.LoadAsync("sess_approved"))!;
        return engine.ResumeConversation(saved.Session.SystemPrompt, savedTools: null,
            [.. saved.Turns.SelectMany(kept => kept.Messages)]);
    }

    /// <summary>A model's answer that pays the amount, with a call id of its own.</summary>
    private static Func<IList<ChatMessage>, ChatResponse> Pays(int amount) => _ =>
        new ChatResponse(new ChatMessage(ChatRole.Assistant,
        [
            new FunctionCallContent($"c{Guid.NewGuid():N}", nameof(PayTools.Pay),
                new Dictionary<string, object?> { ["amount"] = amount })
        ]));

    /// <summary>A model's answer that says it's done.</summary>
    private static Func<IList<ChatMessage>, ChatResponse> Says() => _ =>
        new ChatResponse(new ChatMessage(ChatRole.Assistant, "done"));

    /// <summary>Every update of a turn.</summary>
    private static async Task<List<ChatResponseUpdate>> StreamAsync(IAsyncEnumerable<ChatResponseUpdate> turn)
    {
        var updates = new List<ChatResponseUpdate>();
        await foreach (var update in turn) updates.Add(update);
        return updates;
    }

    /// <summary>The requests for approval a turn ended with.</summary>
    private static List<ToolApprovalRequestContent> RequestsIn(IEnumerable<ChatResponseUpdate> updates) =>
        [.. updates.SelectMany(update => update.Contents).OfType<ToolApprovalRequestContent>()];
}
