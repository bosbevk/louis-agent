using LouisAgent.Abstractions.Tools;
using LouisAgent.Api.Sessions.Opening;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Api.Sessions.Store;
using LouisAgent.Api.Sessions.Store.Records;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Agent.Tools;
using LouisAgent.Core.Prompting.Providers;
using LouisAgent.Core.Usage.Records;
using LouisAgent.SessionStream.Wire.Requests.Approvals;
using LouisAgent.Testing;
using Microsoft.Extensions.AI;
using DescriptionAttribute = System.ComponentModel.DescriptionAttribute;

namespace LouisAgent.Api.Testing.Sessions;

/// <summary>
/// What a session store keeps of an approval: a chat whose call the person approved for this chat, saved and loaded
/// back as a restart would, still remembers that exact call, because the decision is in the history the store keeps.
/// One check, run on each store by its own fixture, as <see cref="SessionStoreContract"/>'s are.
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

    /// <summary>
    /// A call approved for this chat, saved in the store and loaded back, runs unasked in the chat brought back.
    /// </summary>
    public static async Task ACallApprovedForThisChat_IsRememberedFromTheStore(ISessionStore store)
    {
        var tools = new PayTools();
        var model = new FakeChatClient(Pays(5), Says(), Pays(5), Says());
        var engine = AgentEngine
            .CreateBuilder(new CompositeSkillProvider(), model, TestPaths.Agent(), new EngineLimits())
            .WithToolsets([tools]).WithApprovals(AskBeforeDestructive.Instance).WithAudit(InMemoryAuditSink.Shared)
            .Build();
        var chat = engine.StartConversation();
        var asked = await StreamAsync(engine.StreamPromptAsync(chat, "pay 5"));
        engine.AnswerApproval(chat, RequestsIn(asked).Single().RequestId, ApprovalChoice.ApprovedForThisChat);
        await StreamAsync(engine.StreamAnswersAsync(chat));

        // Kept as the API keeps a chat, then read back as a restart reads it.
        var opening = new StoredSession("sess_approved", new SessionRequest([], UsageTags.None), Opened,
            chat.Messages[0].Text, null, null);
        await store.SaveOpeningAsync(opening);
        var turn = new StoredTurn(1, Opened, [.. chat.Messages.Skip(1)], new Dictionary<string, string>(),
            new ToolsFingerprint("3f9c0a1b"));
        await store.AppendTurnAsync("sess_approved", turn);
        var saved = (await store.LoadAsync("sess_approved"))!;
        var restored = engine.ResumeConversation(saved.Session.SystemPrompt, savedTools: null,
            [.. saved.Turns.SelectMany(kept => kept.Messages)]);

        var again = await StreamAsync(engine.StreamPromptAsync(restored, "again"));

        Assert.Multiple(() =>
        {
            Assert.That(RequestsIn(again), Is.Empty, "the chat brought back from the store forgot the approval");
            Assert.That(tools.Paid, Is.EqualTo(new[] { 5, 5 }));
        });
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
