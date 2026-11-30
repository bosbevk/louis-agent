using System.Text.Json;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Prompting.Providers;
using LouisAgent.SessionStream.Wire.Requests.Approvals;
using LouisAgent.Testing;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Agent.Approvals.Answers;

/// <summary>
/// "Approved for this chat" is a decision the chat's history holds: it counts only once its set goes on, a set the
/// person's new words cancel leaves nothing standing, and a chat brought back from its saved history remembers it for
/// the same tool with exactly the same arguments, while a set left half answered is asked again.
/// </summary>
public class ThisChatAcrossARestartTests
{
    /// <summary>
    /// A call approved for this chat in a set the person's new message cancels is no standing approval: the same call
    /// later is asked about again.
    /// </summary>
    [Test]
    public async Task ACancelledSet_LeavesNoStandingApproval()
    {
        var (engine, tools, chat) = Chat(Pays(5, 9), Pays(5), Says());
        var asked = await StreamAsync(engine.StreamPromptAsync(chat, "pay both"));
        engine.AnswerApproval(chat, RequestsIn(asked)[0].RequestId, ApprovalChoice.ApprovedForThisChat);

        var next = await StreamAsync(engine.StreamPromptAsync(chat, "actually, don't make payments"));

        Assert.Multiple(() =>
        {
            Assert.That(RequestsIn(next), Has.Count.EqualTo(1), "a cancelled set's approval ran the call unasked");
            Assert.That(tools.Paid, Is.Empty);
        });
    }

    /// <summary>
    /// A chat brought back from its saved history remembers the call approved for it, and still asks about the same
    /// tool with other arguments.
    /// </summary>
    [Test]
    public async Task ARestoredChat_RemembersTheExactCallApprovedForIt()
    {
        var (engine, tools, chat) = Chat(Pays(5), Says(), Pays(5), Says(), Pays(9), Says());
        var asked = await StreamAsync(engine.StreamPromptAsync(chat, "pay 5"));
        engine.AnswerApproval(chat, RequestsIn(asked).Single().RequestId, ApprovalChoice.ApprovedForThisChat);
        await StreamAsync(engine.StreamAnswersAsync(chat));

        var restored = Restored(engine, chat);
        var same = await StreamAsync(engine.StreamPromptAsync(restored, "again"));
        var other = await StreamAsync(engine.StreamPromptAsync(restored, "pay 9"));

        Assert.Multiple(() =>
        {
            Assert.That(RequestsIn(same), Is.Empty, "the restored chat forgot the call approved for it");
            Assert.That(RequestsIn(other), Has.Count.EqualTo(1), "other arguments ran unasked");
            Assert.That(tools.Paid, Is.EqualTo(new[] { 5, 5 }));
        });
    }

    /// <summary>
    /// An answer kept before its set went on isn't in the history, so a chat brought back asks every request of the
    /// set again, and remembers nothing from it.
    /// </summary>
    [Test]
    public async Task AHalfAnsweredSet_IsAskedAgainAfterARestore()
    {
        var (engine, _, chat) = Chat(Pays(5, 9), Says());
        var asked = await StreamAsync(engine.StreamPromptAsync(chat, "pay both"));
        engine.AnswerApproval(chat, RequestsIn(asked)[0].RequestId, ApprovalChoice.ApprovedForThisChat);

        var restored = Restored(engine, chat);

        Assert.Multiple(() =>
        {
            Assert.That(restored.ApprovalsOutstanding, Is.EqualTo(2));
            Assert.That(restored.Answers.Remembers(RequestsIn(asked)[0]), Is.False);
        });
    }

    /// <summary>The chat brought back from its messages written and read as JSON, as the store keeps them.</summary>
    private static Conversation Restored(AgentEngine engine, Conversation chat)
    {
        string written = JsonSerializer.Serialize(chat.Messages.Skip(1), AIJsonUtilities.DefaultOptions);
        var read = JsonSerializer.Deserialize<List<ChatMessage>>(written, AIJsonUtilities.DefaultOptions) ?? [];
        return engine.ResumeConversation(chat.Messages[0].Text, savedTools: null, read);
    }

    /// <summary>An engine that asks before anything destructive, on a model that answers by the script.</summary>
    private static (AgentEngine Engine, PayTools Tools, Conversation Chat) Chat(
        params Func<IList<ChatMessage>, ChatResponse>[] script)
    {
        var tools = new PayTools();
        var engine = AgentEngine.CreateBuilder(new CompositeSkillProvider(), new FakeChatClient(script),
            TestPaths.Agent()).WithToolsets([tools]).WithApprovals(AskBeforeDestructive.Instance).Build();
        return (engine, tools, engine.StartConversation());
    }

    /// <summary>A model's answer that pays each amount, each call with an id of its own.</summary>
    private static Func<IList<ChatMessage>, ChatResponse> Pays(params int[] amounts) => _ =>
        new ChatResponse(new ChatMessage(ChatRole.Assistant,
        [
            .. amounts.Select(amount => new FunctionCallContent($"c{Guid.NewGuid():N}", nameof(PayTools.Pay),
                new Dictionary<string, object?> { ["amount"] = amount }))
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
