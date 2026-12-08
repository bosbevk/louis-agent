using LouisAgent.Core.Agent;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Agent.Turns;
using LouisAgent.Core.Prompting.Providers;
using LouisAgent.SessionStream.Wire.Requests.Approvals;
using LouisAgent.Testing;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Agent.Approvals.Answers;

/// <summary>
/// A call approved for this chat: the same tool with exactly the same arguments is answered by the engine itself the
/// next time, unseen, and the turn goes on; other arguments are asked about again; and a model that keeps repeating the
/// call is stopped by the message's tool-round limit, the next one then shown to the person.
/// </summary>
public class ApprovedForThisChatTests
{
    /// <summary>The next time, the same call runs without a request, and the turn goes on to its end.</summary>
    [Test]
    public async Task TheSameCallNextTime_RunsUnasked()
    {
        var (engine, tools, chat) = Chat(Pays(5), Says(), Pays(5), Says());
        await ApprovedForThisChatAsync(engine, chat);

        var next = await StreamAsync(engine.StreamPromptAsync(chat, "again"));

        Assert.Multiple(() =>
        {
            Assert.That(RequestsIn(next), Is.Empty, "the remembered call was shown for approval");
            Assert.That(tools.Paid, Is.EqualTo(new[] { 5, 5 }));
            Assert.That(next.SelectMany(update => update.Contents).OfType<TextContent>().Select(text => text.Text),
                Does.Contain("done"));
        });
    }

    /// <summary>The same tool with other arguments is asked about again, and doesn't run.</summary>
    [Test]
    public async Task OtherArguments_AreAskedAgain()
    {
        var (engine, tools, chat) = Chat(Pays(5), Says(), Pays(9), Says());
        await ApprovedForThisChatAsync(engine, chat);

        var next = await StreamAsync(engine.StreamPromptAsync(chat, "pay 9"));

        Assert.Multiple(() =>
        {
            Assert.That(RequestsIn(next), Has.Count.EqualTo(1));
            Assert.That(tools.Paid, Is.EqualTo(new[] { 5 }));
        });
    }

    /// <summary>
    /// A model that keeps repeating the remembered call goes on by itself only within the message's tool-round limit;
    /// then the call is shown for approval and nothing more is asked of the model.
    /// </summary>
    [Test]
    public async Task ARepeatingModel_IsStoppedByTheToolRoundLimit()
    {
        var script = new List<Func<IList<ChatMessage>, ChatResponse>>
        {
            Pays(5),
            Says()
        };
        script.AddRange(Enumerable.Repeat(Pays(5), 40));
        var (engine, tools, chat) = Chat([.. script]);
        await ApprovedForThisChatAsync(engine, chat);
        int paidBefore = tools.Paid.Count;

        var next = await StreamAsync(engine.StreamPromptAsync(chat, "again"));

        Assert.Multiple(() =>
        {
            Assert.That(RequestsIn(next), Has.Count.EqualTo(1), "the call past the limit wasn't shown to the person");
            Assert.That(tools.Paid.Count - paidBefore, Is.InRange(1, new TurnLimits().ToolRounds));
        });
    }

    /// <summary>The person asks, approves the call for this chat, and the turn it sends runs it.</summary>
    private static async Task ApprovedForThisChatAsync(AgentEngine engine, Conversation chat)
    {
        var asked = await StreamAsync(engine.StreamPromptAsync(chat, "pay 5"));
        engine.AnswerApproval(chat, RequestsIn(asked).Single().RequestId, ApprovalChoice.ApprovedForThisChat);
        await StreamAsync(engine.StreamAnswersAsync(chat));
    }

    /// <summary>A chat on an engine that asks before anything destructive, its model following this script.</summary>
    private static (AgentEngine Engine, PayTools Tools, Conversation Chat) Chat(
        params Func<IList<ChatMessage>, ChatResponse>[] script)
    {
        var tools = new PayTools();
        var engine = AgentEngine.CreateBuilder(new CompositeSkillProvider(), new FakeChatClient(script),
                TestPaths.Agent(), new EngineLimits()).WithToolsets([tools])
            .WithApprovals(AskBeforeDestructive.Instance)
            .WithAudit(InMemoryAuditSink.Shared).Build();
        return (engine, tools, engine.StartConversation());
    }

    /// <summary>The model pays the amount, in a call of its own.</summary>
    private static Func<IList<ChatMessage>, ChatResponse> Pays(int amount) => _ =>
        new ChatResponse(new ChatMessage(ChatRole.Assistant,
        [
            new FunctionCallContent($"c{Guid.NewGuid():N}", nameof(PayTools.Pay),
                new Dictionary<string, object?> { ["amount"] = amount })
        ]));

    /// <summary>The model says it is done.</summary>
    private static Func<IList<ChatMessage>, ChatResponse> Says() => _ =>
        new ChatResponse(new ChatMessage(ChatRole.Assistant, "done"));

    /// <summary>A turn streamed whole.</summary>
    private static async Task<List<ChatResponseUpdate>> StreamAsync(IAsyncEnumerable<ChatResponseUpdate> turn)
    {
        var updates = new List<ChatResponseUpdate>();
        await foreach (var update in turn) updates.Add(update);
        return updates;
    }

    /// <summary>The requests for approval the person was shown.</summary>
    private static List<ToolApprovalRequestContent> RequestsIn(IEnumerable<ChatResponseUpdate> updates) =>
        [.. updates.SelectMany(update => update.Contents).OfType<ToolApprovalRequestContent>()];
}
