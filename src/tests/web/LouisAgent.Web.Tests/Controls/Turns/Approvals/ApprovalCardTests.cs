using LouisAgent.Web.Chats;
using LouisAgent.Web.Chats.Approvals;
using LouisAgent.Web.Controls.Turns;
using LouisAgent.Web.Text;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Tests.Controls.Turns.Approvals;

/// <summary>
/// The card a finished turn draws for a call waiting on the person: the tool and two buttons while it waits, the
/// answer handed on when one is pressed, and the answer shown in their place once given, the finished turn drawing
/// again for it.
/// </summary>
public class ApprovalCardTests
{
    /// <summary>A turn that ended waiting on one call to write a file.</summary>
    private static Turn Waiting() => new()
    {
        Approvals = [new PendingApproval { RequestId = "r1", ToolName = "WriteWorkspaceFile", Input = "notes.md" }]
    };

    /// <summary>A waiting call draws its tool and two buttons, and Approve hands on a yes for that request.</summary>
    [Test]
    public void AWaitingCall_DrawsTwoButtons_AndApproveHandsOnAYes()
    {
        using var ctx = Context();
        var turn = Waiting();
        ApprovalAnswer? given = null;
        var cut = ctx.Render<TurnView>(p => p.Add(x => x.Turn, turn).Add(x => x.Streaming, false)
            .Add(x => x.Answered, answer => given = answer));

        var buttons = cut.FindAll(".approval-card button");
        buttons.First(button => button.TextContent.Contains("Approve")).Click();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find(".approval-card").TextContent, Does.Contain("WriteWorkspaceFile"));
            Assert.That(buttons, Has.Count.EqualTo(2));
            Assert.That(given?.Request, Is.SameAs(turn.Approvals[0]));
            Assert.That(given?.Approved, Is.True);
        });
    }

    /// <summary>Once the call has its answer, the finished turn draws again with the answer and no buttons.</summary>
    [Test]
    public void AnAnsweredCall_ShowsItsAnswer_InAFinishedTurn()
    {
        using var ctx = Context();
        var turn = Waiting();
        var cut = ctx.Render<TurnView>(p => p.Add(x => x.Turn, turn).Add(x => x.Streaming, false));

        turn.Approvals[0].Approved = false;
        cut.Render(p => p.Add(x => x.Turn, turn).Add(x => x.Streaming, false));

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll(".approval-card button"), Is.Empty);
            Assert.That(cut.Find(".approval-card").TextContent, Does.Contain(new ChatText().Approvals.Rejected));
        });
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
