using LouisAgent.Core.Agent.Tools;
using LouisAgent.Testing;
using Microsoft.Extensions.AI;
using static LouisAgent.Core.Tests.Agent.Approvals.Proof.ApprovalScript;

namespace LouisAgent.Core.Tests.Agent.Approvals.Proof;

/// <summary>
/// The first promise: a call to a tool that needs approval comes back as a request, and the tool never runs, on every
/// path the engine has, the calls one at a time or at once, and through the engine's own wrapper.
/// </summary>
public class ApprovalAskedTests
{
    /// <summary>A guarded call is asked about and never run, and the model isn't asked again.</summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task AGuardedCall_IsAsked_AndNeverRuns(bool concurrent)
    {
        var script = new ApprovalScript();
        var model = new FakeChatClient(_ => Calls(PayCall("c1", 5)), _ => Says("should not be asked"));

        var turn = await TurnAsync(PipelineOver(model, concurrent), [new(ChatRole.User, "pay 5")],
            [script.Guarded, script.Plain]);

        var asked = RequestsIn(turn);
        Assert.Multiple(() =>
        {
            Assert.That(asked.Select(request => ((FunctionCallContent)request.ToolCall).Name),
                Is.EqualTo(new[] { Pay }));
            Assert.That(script.Paid, Is.Empty, "the guarded tool ran before its approval");
            Assert.That(model.Requests, Has.Count.EqualTo(1));
        });
    }

    /// <summary>
    /// A call that needs no approval, in the same answer as one that does, is asked about too, as the tool loop's docs
    /// say, and neither runs.
    /// </summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task APlainCallBesideAGuardedOne_IsAskedToo(bool concurrent)
    {
        var script = new ApprovalScript();
        var model = new FakeChatClient(_ => Calls(PayCall("c1", 5), ReadCall("c2")));

        var turn = await TurnAsync(PipelineOver(model, concurrent), [new(ChatRole.User, "read, then pay")],
            [script.Guarded, script.Plain]);

        Assert.Multiple(() =>
        {
            Assert.That(RequestsIn(turn).Select(request => request.ToolCall.CallId),
                Is.EquivalentTo(new[] { "c1", "c2" }));
            Assert.That(script.Paid, Is.Empty);
            Assert.That(script.Reads, Is.Zero);
        });
    }

    /// <summary>
    /// The engine wraps a tool it keeps once a chat has started (<see cref="FrozenTool"/>); the mark still reaches the
    /// tool loop through it, so the wrapped tool is asked about too.
    /// </summary>
    [Test]
    public async Task AGuardedCall_ThroughTheEnginesWrapper_IsAsked()
    {
        var script = new ApprovalScript();
        var model = new FakeChatClient(_ => Calls(PayCall("c1", 5)));
        var wrapped = new FrozenTool(script.Guarded, _ => true);

        var turn = await TurnAsync(PipelineOver(model, concurrent: false), [new(ChatRole.User, "pay 5")], [wrapped]);

        Assert.Multiple(() =>
        {
            Assert.That(RequestsIn(turn), Has.Count.EqualTo(1));
            Assert.That(script.Paid, Is.Empty);
        });
    }
}
