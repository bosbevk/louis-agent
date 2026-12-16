using LouisAgent.Core.Config.Limits;
using LouisAgent.Testing;
using Microsoft.Extensions.AI;
using static LouisAgent.Core.Tests.Agent.Approvals.Proof.ApprovalScript;

namespace LouisAgent.Core.Tests.Agent.Approvals.Proof;

/// <summary>
/// The seventh promise: cancellation and failure leave no call hanging. Every call the model is sent has its result,
/// and a chat whose answering turn was cancelled, or whose approved tool failed, can go on.
/// </summary>
public class ApprovalEndingTests
{
    /// <summary>
    /// The answering turn, cancelled, then sent again with the same answer, runs the approved call once in all, never
    /// twice, and the model then reads its result.
    /// </summary>
    [Test]
    public async Task AnAnsweringTurnCancelled_AndSentAgain_RunsTheCallOnce()
    {
        var script = new ApprovalScript();
        var model = new FakeChatClient(_ => Calls(PayCall("c1", 5)), _ => Says("paid"), _ => Says("paid"));
        var client = PipelineOver(model, concurrent: false);
        List<ChatMessage> history = [new(ChatRole.User, "pay 5")];

        var asked = await TurnAsync(client, history, [script.Guarded]);
        history.AddRange(asked.Messages);
        history.Add(new ChatMessage(ChatRole.User, [RequestsIn(asked).Single().CreateResponse(approved: true)]));
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        try
        {
            await TurnAsync(client, history, [script.Guarded], cancelled.Token);
        }
        catch (OperationCanceledException)
        {
            // A cancelled turn may stop here; what matters is what the next one does.
        }

        await TurnAsync(client, history, [script.Guarded]);

        Assert.Multiple(() =>
        {
            Assert.That(script.Paid, Is.EqualTo(new[] { 5 }), "the approved call didn't run exactly once in all");
            Assert.That(CallsWithoutAResult(model.Requests[^1].Messages), Is.Empty);
        });
    }

    /// <summary>
    /// An approved tool that throws still gives the model a result for its call, which says it failed.
    /// </summary>
    [Test]
    public async Task AnApprovedToolThatThrows_GivesTheModelAResult()
    {
        var failing = new ApprovalRequiredAIFunction(AIFunctionFactory.Create(Declined, Pay));
        var model = new FakeChatClient(_ => Calls(PayCall("c1", 5)), _ => Says("it failed"));
        var client = PipelineOver(model, concurrent: false);
        List<ChatMessage> history = [new(ChatRole.User, "pay 5")];

        var asked = await TurnAsync(client, history, [failing]);
        history.AddRange(asked.Messages);
        history.Add(new ChatMessage(ChatRole.User, [RequestsIn(asked).Single().CreateResponse(approved: true)]));
        await TurnAsync(client, history, [failing]);

        var sent = model.Requests[^1].Messages;
        var result = sent.SelectMany(message => message.Contents).OfType<FunctionResultContent>()
            .Single(content => content.CallId == "c1");
        Assert.Multiple(() =>
        {
            Assert.That(CallsWithoutAResult(sent), Is.Empty);
            Assert.That(result.Result?.ToString(), Does.Contain("the card was declined"));
        });
    }

    /// <summary>
    /// An approved call that fails, then a failing call in every round the host allows, still ends in the model's
    /// answer, whole and streamed.
    /// </summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task AnApprovedCallThatFails_ThenEveryRoundFailing_StillEndsInAnAnswer(bool streamed)
    {
        var rounds = Enumerable.Range(1, new TurnLimits().ToolRounds).Select(round => $"r{round}").ToList();
        var model = new FakeChatClient([
            _ => Calls(PayCall("c1", 5)),
            .. rounds.Select<string, Func<IList<ChatMessage>, ChatResponse>>(id => _ => Calls(ReadCall(id))),
            _ => Says("nothing worked")
        ]);
        var client = PipelineOver(model, concurrent: false);
        List<AITool> tools =
        [
            new ApprovalRequiredAIFunction(AIFunctionFactory.Create(Declined, Pay)),
            AIFunctionFactory.Create(Unreadable, Read)
        ];
        List<ChatMessage> history = [new(ChatRole.User, "pay 5")];

        var asked = await TurnAsync(client, history, tools);
        history.AddRange(asked.Messages);
        history.Add(new ChatMessage(ChatRole.User, [RequestsIn(asked).Single().CreateResponse(approved: true)]));
        ChatResponse? answered = null;
        Assert.DoesNotThrowAsync(async () => answered = streamed
            ? await TurnAsync(client, history, tools)
            : await client.GetResponseAsync(history, new ChatOptions { Tools = tools }), "the failures ended the turn");

        var failed = model.Requests[^1].Messages.SelectMany(message => message.Contents)
            .OfType<FunctionResultContent>().Where(result => result.Exception is not null)
            .Select(result => result.CallId);
        Assert.Multiple(() =>
        {
            Assert.That(answered?.Text, Is.EqualTo("nothing worked"));
            Assert.That(failed, Is.EqualTo((string[])["c1", .. rounds]), "the model didn't read every failure");
        });
    }

    /// <summary>A read that fails, with no approval asked first.</summary>
    private static string Unreadable() => throw new InvalidOperationException("the ledger is locked");

    /// <summary>A payment the card refuses, so the approved tool fails.</summary>
    private static string Declined(int amount) => throw new InvalidOperationException("the card was declined");

    /// <summary>The ids of the calls in these messages that have no result among them.</summary>
    private static List<string> CallsWithoutAResult(IEnumerable<ChatMessage> messages)
    {
        var contents = messages.SelectMany(message => message.Contents).ToList();
        var answered = contents.OfType<FunctionResultContent>().Select(result => result.CallId).ToHashSet();
        return
        [
            .. contents.OfType<FunctionCallContent>().Select(call => call.CallId).Where(id => !answered.Contains(id))
        ];
    }
}
