using LouisAgent.SessionStream.Wire.Requests.Approvals;
using LouisAgent.Web.Chats;
using LouisAgent.Web.Chats.Approvals;
using LouisAgent.Web.Controls.Turns;
using LouisAgent.Web.Controls.Turns.Approvals;
using LouisAgent.Web.Testing;
using LouisAgent.Web.Text;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Tests.Controls.Turns.Approvals;

/// <summary>
/// The card a finished turn draws for a call waiting on the person: the tool and its buttons while it waits, the
/// answer handed on when one is pressed, and the answer shown in their place once given, the finished turn drawing
/// again for it.
/// </summary>
public class ApprovalCardTests
{
    /// <summary>A turn that ended waiting on one call to write a file.</summary>
    private static Turn Waiting() => new()
    {
        Approvals = [new PendingApproval("r1", "WriteWorkspaceFile") { Input = "notes.md" }]
    };

    /// <summary>
    /// A waiting call draws its tool and three buttons, and each hands on its own answer for that request.
    /// </summary>
    [TestCase(0, ApprovalChoice.Approved)]
    [TestCase(1, ApprovalChoice.ApprovedForThisChat)]
    [TestCase(2, ApprovalChoice.Rejected)]
    public void AWaitingCall_DrawsThreeButtons_EachHandingOnItsAnswer(int button, ApprovalChoice choice)
    {
        using var ctx = Context();
        var turn = Waiting();
        ApprovalAnswer? given = null;
        var cut = ctx.Render<TurnView>(p => p.Add(x => x.Turn, turn).Add(x => x.Streaming, false)
            .Add(x => x.Answered, answer => given = answer));

        var buttons = cut.FindAll(".approval-card button");
        buttons[button].Click();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find(".approval-card").TextContent, Does.Contain("WriteWorkspaceFile"));
            Assert.That(buttons, Has.Count.EqualTo(3));
            Assert.That(given?.Request, Is.SameAs(turn.Approvals[0]));
            Assert.That(given?.Choice, Is.EqualTo(choice));
        });
    }

    /// <summary>
    /// A call asked every time draws two buttons, Approve and Reject, each handing on its own answer: no yes for the
    /// chat.
    /// </summary>
    [TestCase(0, ApprovalChoice.Approved)]
    [TestCase(1, ApprovalChoice.Rejected)]
    public void ACallAskedEveryTime_DrawsApproveAndReject_AndNoYesForTheChat(int button, ApprovalChoice choice)
    {
        using var ctx = Context();
        var turn = new Turn
        {
            Approvals = [new PendingApproval("r1", "WriteWorkspaceFile") { EachTime = true }]
        };
        ApprovalAnswer? given = null;
        var cut = ctx.Render<TurnView>(p => p.Add(x => x.Turn, turn).Add(x => x.Streaming, false)
            .Add(x => x.Answered, answer => given = answer));

        var buttons = cut.FindAll(".approval-card button");
        string[] named = [.. buttons.Select(drawn => drawn.TextContent.Trim())];
        buttons[button].Click();

        var words = new ChatText().Approvals;
        Assert.Multiple(() =>
        {
            Assert.That(named, Is.EqualTo(new[] { words.Approve, words.Reject }));
            Assert.That(given?.Choice, Is.EqualTo(choice));
        });
    }

    /// <summary>Once the call has its answer, the finished turn draws again with the answer and no buttons.</summary>
    [Test]
    public void AnAnsweredCall_ShowsItsAnswer_InAFinishedTurn()
    {
        using var ctx = Context();
        var turn = Waiting();
        var cut = ctx.Render<TurnView>(p => p.Add(x => x.Turn, turn).Add(x => x.Streaming, false));

        turn.Approvals[0].TakeAnswer(ApprovalChoice.ApprovedForThisChat);
        cut.Render(p => p.Add(x => x.Turn, turn).Add(x => x.Streaming, false));

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll(".approval-card button"), Is.Empty);
            Assert.That(cut.Find(".approval-card").TextContent,
                Does.Contain(new ChatText().Approvals.ApprovedForThisChat));
        });
    }

    /// <summary>
    /// A chat nobody answers through, such as a recording, draws its waiting card with no buttons, since a press could
    /// go nowhere.
    /// </summary>
    [Test]
    public void AWaitingCall_InAChatNobodyAnswers_DrawsNoButtons()
    {
        using var ctx = Context();

        var cut = ctx.Render<TurnView>(p => p.Add(x => x.Turn, Waiting()).Add(x => x.Streaming, false));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find(".approval-card").TextContent, Does.Contain("WriteWorkspaceFile"));
            Assert.That(cut.FindAll(".approval-card button"), Is.Empty);
        });
    }

    /// <summary>
    /// A request the person's new message wrote over says so, with no buttons, so an old card can't answer again.
    /// </summary>
    [Test]
    public void AWrittenOverCall_SaysSo_WithNoButtons()
    {
        using var ctx = Context();
        var turn = Waiting();
        turn.Approvals[0].State = ApprovalState.WrittenOver;

        var cut = ctx.Render<TurnView>(p => p.Add(x => x.Turn, turn).Add(x => x.Streaming, false));

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll(".approval-card button"), Is.Empty);
            Assert.That(cut.Find(".approval-card").TextContent,
                Does.Contain(new ChatText().Approvals.WrittenOver));
        });
    }

    /// <summary>The waiting card shows the tool, its input and three ways to answer.</summary>
    [Test]
    public void AWaitingCall_MatchesTheGoldenFile()
    {
        using var ctx = Context();

        var cut = ctx.Render<ApprovalCard>(p => p.Add(x => x.Request, Waiting().Approvals[0])
            .Add(x => x.OnAnswer, _ => { }).Add(x => x.CanAnswer, true));

        Snapshots.Match("Controls/Turns/Approvals/ApprovalCard.waiting.html", cut.Markup);
    }

    /// <summary>A test's own Blazor, with the chat's words.</summary>
    private static BunitContext Context()
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton(new ChatText());
        return ctx;
    }
}
