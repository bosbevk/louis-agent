using LouisAgent.Testing;
using Microsoft.Extensions.AI;
using static LouisAgent.Core.Tests.Agent.Approvals.Proof.ApprovalScript;

namespace LouisAgent.Core.Tests.Agent.Approvals.Proof;

/// <summary>
/// The second and third promises: an approval resumes the original call, once, with its own arguments, and the model
/// reads its result; a rejection never runs the tool, and the model reads that it was rejected, not a success.
/// </summary>
public class ApprovalAnsweredTests
{
    /// <summary>
    /// An approved call runs once, with the arguments the model gave it, and its result reaches the model.
    /// </summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task AnApproval_RunsTheOriginalCallOnce(bool concurrent)
    {
        var script = new ApprovalScript();
        var model = new FakeChatClient(_ => Calls(PayCall("c1", 5)), _ => Says("paid"));
        var client = PipelineOver(model, concurrent);
        List<ChatMessage> history = [new(ChatRole.User, "pay 5")];

        var asked = await TurnAsync(client, history, [script.Guarded]);
        history.AddRange(asked.Messages);
        history.Add(new ChatMessage(ChatRole.User, [RequestsIn(asked).Single().CreateResponse(approved: true)]));
        var answered = await TurnAsync(client, history, [script.Guarded]);

        var result = ResultSentFor("c1", model);
        Assert.Multiple(() =>
        {
            Assert.That(script.Paid, Is.EqualTo(new[] { 5 }));
            Assert.That(result?.Result?.ToString(), Does.Contain("paid 5"));
            Assert.That(answered.Text, Is.EqualTo("paid"));
        });
    }

    /// <summary>
    /// A rejected call never runs; the model reads a result for that call that says it was rejected, with the reason:
    /// in 10.10.0, "Tool call invocation rejected." and then the reason given.
    /// </summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task ARejection_NeverRunsTheCall_AndTheModelReadsItWasRejected(bool concurrent)
    {
        var script = new ApprovalScript();
        var model = new FakeChatClient(_ => Calls(PayCall("c1", 5)), _ => Says("not paid"));
        var client = PipelineOver(model, concurrent);
        List<ChatMessage> history = [new(ChatRole.User, "pay 5")];

        var asked = await TurnAsync(client, history, [script.Guarded]);
        history.AddRange(asked.Messages);
        var rejected = RequestsIn(asked).Single().CreateResponse(approved: false, reason: "the person said no");
        history.Add(new ChatMessage(ChatRole.User, [rejected]));
        await TurnAsync(client, history, [script.Guarded]);

        var result = ResultSentFor("c1", model);
        Assert.Multiple(() =>
        {
            Assert.That(script.Paid, Is.Empty, "a rejected call ran");
            Assert.That(result, Is.Not.Null, "the model read no result for the rejected call");
            Assert.That(result!.Result?.ToString(), Does.Contain("rejected").IgnoreCase);
            Assert.That(result.Result?.ToString(), Does.Contain("the person said no"));
        });
    }

    /// <summary>The result the model was sent for this call, in its last request.</summary>
    private static FunctionResultContent? ResultSentFor(string callId, FakeChatClient model) =>
        model.Requests[^1].Messages.SelectMany(message => message.Contents).OfType<FunctionResultContent>()
            .SingleOrDefault(result => result.CallId == callId);
}
