using LouisAgent.Api.Contracts.Budgets.Asks;
using LouisAgent.Web.Scripts;
using LouisAgent.Web.Chats;
using LouisAgent.Web.Controls.Turns;
using LouisAgent.Web.Text;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Tests.Controls.Turns;

/// <summary>
/// One turn as the chat shows it, rendered with bUnit from the recorded turn and pinned to a golden file. The
/// component highlights code through JS after each render; the loose JS interop answers that call with nothing, as a
/// browser without the script would.
/// </summary>
public class TurnViewTests
{
    /// <summary>A finished turn matches the golden file.</summary>
    [Test]
    public async Task AFinishedTurn_MatchesTheGoldenFile()
    {
        var turn = await SessionStreamFixture.ReplayAsync();
        await using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton(new ChatText());

        var cut = ctx.Render<TurnView>(p => p.Add(x => x.Turn, turn).Add(x => x.Streaming, false));

        // The turn's own module (CL31): imported once, asked to highlight the blocks, nothing else.
        Assert.That(ctx.JSInterop.Invocations.Select(i => i.Identifier).Distinct(),
            Is.EqualTo(new[] { "import", "highlightBlocks" }));
        Assert.That(ctx.JSInterop.Invocations.Single(i => i.Identifier == "import").Arguments[0],
            Is.EqualTo(FrameworkScripts.TurnView));
        Snapshots.Match("Controls/Turns/TurnView.html", cut.Markup);
    }

    /// <summary>
    /// A chat on a business's website shows no usage line (F127.2, Louis: "hide it in the demo"): a customer never
    /// sees tokens; told to show it, a finished turn has one.
    /// </summary>
    [Test]
    public async Task AFinishedTurn_ShowsItsUsage_UnlessToldNot()
    {
        var turn = await SessionStreamFixture.ReplayAsync();
        await using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton(new ChatText());

        var shown = ctx.Render<TurnView>(p => p.Add(x => x.Turn, turn));
        var hidden = ctx.Render<TurnView>(p => p.Add(x => x.Turn, turn).Add(x => x.ShowUsage, false));

        Assert.Multiple(() =>
        {
            Assert.That(shown.FindAll(".assistant-message > .usage"), Has.Count.EqualTo(1));
            Assert.That(hidden.FindAll(".assistant-message > .usage"), Is.Empty);
        });
    }

    /// <summary>A streaming turn shows what the asked agent is doing.</summary>
    [Test]
    public async Task AStreamingTurn_ShowsWhatTheAskedAgentIsDoing()
    {
        var turn = await SessionStreamFixture.ReplayAsync();
        // Still running: no stop or usage yet, the cook's call has no result, and its own last step is a search.
        turn.StopReason = null;
        turn.Usage = null;
        var call = turn.Blocks.Single(b => b.ToolName == Delegation.AskToolName);
        call.ToolResult = null;
        turn.Blocks.RemoveAll(b => b != call);
        call.SubTurn!.Blocks.RemoveAll(b => b.Kind != BlockKind.Tool);
        // A live child names its role when its stream starts; this recording is older than that, so it's set here.
        call.SubTurn.Role = SessionStreamFixture.CookRole;
        await using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton(new ChatText
        {
            RolePhases = new Dictionary<string, RolePhases>
            {
                [SessionStreamFixture.CookRole] = new("Looking for ingredients", "Building the recipe")
            }
        });

        var cut = ctx.Render<TurnView>(p => p.Add(x => x.Turn, turn).Add(x => x.Streaming, true));

        Assert.That(cut.Find(".working").TextContent, Does.Contain("Looking for ingredients"));
        Assert.That(cut.FindAll(".assistant-message > .usage"), Is.Empty, "no usage line for the turn while it runs");
    }

    /// <summary>
    /// A budget's warning is drawn in the answer as a notice with its words (F7.2), and closing it puts it away, on a
    /// finished turn too, which otherwise keeps what it drew.
    /// </summary>
    [Test]
    public async Task ABudgetsWarning_IsANotice_ThatCloses()
    {
        var turn = new Turn { Warning = "This chat has used 80% of its spending limit." };
        await using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton(new ChatText());

        var cut = ctx.Render<TurnView>(p => p.Add(x => x.Turn, turn));
        var shown = cut.Find(".assistant-message .notice").TextContent;
        // The chat hands a finished turn the same parameters again, after which it keeps what it drew.
        cut.Render(p => p.Add(x => x.Turn, turn));
        await cut.Find(".assistant-message .notice button").ClickAsync(new());

        Assert.Multiple(() =>
        {
            Assert.That(shown, Does.Contain("This chat has used 80% of its spending limit."));
            Assert.That(cut.FindAll(".assistant-message .notice"), Is.Empty);
            Assert.That(turn.Warning, Is.Null, "gone from the turn the page holds");
        });
    }

    /// <summary>
    /// A chat that may go on past its budget shows Go on (F7.3), and its tap tells the page which turn.
    /// </summary>
    [Test]
    public async Task AnAskThatMayGoOn_ShowsGoOn_AndItsTapTellsThePage()
    {
        var turn = new Turn
        {
            AsksToGoOn = true,
            Ask = BudgetAskState.GoOn
        };
        Turn? tapped = null;
        await using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton(new ChatText());

        var cut = ctx.Render<TurnView>(p => p.Add(x => x.Turn, turn).Add(x => x.GoOn, asked => tapped = asked));
        await cut.Find(".budget-ask button").ClickAsync(new());

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find(".budget-ask button").TextContent, Does.Contain(new ChatText().GoOn));
            Assert.That(tapped, Is.SameAs(turn));
        });
    }

    /// <summary>
    /// A waiting ask says so quietly, and an answer read after the turn finished draws it once more (F7.3), here the
    /// owner's no.
    /// </summary>
    [Test]
    public async Task AWaitingAsk_SaysSo_AndALaterAnswerRedrawsTheFinishedTurn()
    {
        var turn = new Turn
        {
            AsksToGoOn = true,
            Ask = BudgetAskState.Waiting
        };
        var text = new ChatText();
        await using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton(text);

        var cut = ctx.Render<TurnView>(p => p.Add(x => x.Turn, turn));
        string waiting = cut.Find(".budget-ask").TextContent;
        // The chat hands a finished turn the same parameters again, after which it keeps what it drew.
        cut.Render(p => p.Add(x => x.Turn, turn));
        turn.Ask = BudgetAskState.Refused;
        cut.Render(p => p.Add(x => x.Turn, turn));

        Assert.Multiple(() =>
        {
            Assert.That(waiting, Does.Contain(text.WaitingForTheOwner));
            Assert.That(cut.Find(".budget-ask").TextContent, Does.Contain(text.NotThisTime));
        });
    }

    /// <summary>A turn with no ask shows nothing of one.</summary>
    [Test]
    public async Task ATurnWithNoAsk_ShowsNone()
    {
        await using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton(new ChatText());

        var cut = ctx.Render<TurnView>(p => p.Add(x => x.Turn, new Turn { Ask = BudgetAskState.None }));

        Assert.That(cut.FindAll(".budget-ask"), Is.Empty);
    }
}
