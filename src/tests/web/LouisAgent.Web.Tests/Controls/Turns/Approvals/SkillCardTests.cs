using LouisAgent.SessionStream.Wire.Requests.Skills;
using LouisAgent.Web.Chats;
using LouisAgent.Web.Chats.Approvals;
using LouisAgent.Web.Chats.Approvals.Skills;
using LouisAgent.Web.Controls.Turns;
using LouisAgent.Web.Text;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Tests.Controls.Turns.Approvals;

/// <summary>
/// The card a finished turn draws for a skill the agent made: its name and what it does with three buttons while it
/// waits, each handing on its own decision, and the decision shown in their place once taken, the turn drawing again.
/// </summary>
public class SkillCardTests
{
    /// <summary>A turn that made one skill, waiting for the decision.</summary>
    private static Turn Made() => new()
    {
        DraftedSkills =
        [
            new DraftedSkill("line-count")
            {
                Description = "Counts lines.",
                Hash = "4c0e81fb65e0f2de515aa9706ed7df77dca91568c32bf5afab5a39bb2bc1eb35"
            }
        ]
    };

    /// <summary>A waiting skill draws three buttons, each handing on its own decision for that skill.</summary>
    [TestCase(0, SkillDecision.Approved)]
    [TestCase(1, SkillDecision.ThisChatOnly)]
    [TestCase(2, SkillDecision.Rejected)]
    public void AWaitingSkill_DrawsThreeButtons_EachHandingOnItsDecision(int button, SkillDecision decision)
    {
        using var ctx = Context();
        var turn = Made();
        SkillAnswer? given = null;
        var cut = ctx.Render<TurnView>(p => p.Add(x => x.Turn, turn).Add(x => x.Streaming, false)
            .Add(x => x.Decided, answer => given = answer));

        var buttons = cut.FindAll(".skill-card button");
        buttons[button].Click();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find(".skill-card").TextContent, Does.Contain("line-count"));
            Assert.That(buttons, Has.Count.EqualTo(3));
            Assert.That(given?.Skill, Is.SameAs(turn.DraftedSkills[0]));
            Assert.That(given?.Decision, Is.EqualTo(decision));
        });
    }

    /// <summary>
    /// A waiting skill says where to read the whole draft before deciding, and names the version its buttons decide
    /// on by its short hash.
    /// </summary>
    [Test]
    public void AWaitingSkill_SaysWhereToReadIt_WithItsShortHash()
    {
        using var ctx = Context();

        var cut = ctx.Render<TurnView>(p => p.Add(x => x.Turn, Made()).Add(x => x.Streaming, false)
            .Add(x => x.Decided, _ => { }));

        Assert.That(cut.Find(".skill-card").TextContent,
            Does.Contain("/skills line-count").And.Contain("4c0e81fb").And.Not.Contain("4c0e81fb6"));
    }

    /// <summary>A chat nobody decides through, such as a recording, draws the skill with no buttons.</summary>
    [Test]
    public void AnUndecidedSkill_InAChatNobodyDecides_DrawsNoButtons()
    {
        using var ctx = Context();

        var cut = ctx.Render<TurnView>(p => p.Add(x => x.Turn, Made()).Add(x => x.Streaming, false));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find(".skill-card").TextContent, Does.Contain("line-count"));
            Assert.That(cut.FindAll(".skill-card button"), Is.Empty);
        });
    }

    /// <summary>Once decided, the finished turn draws again with the decision and no buttons.</summary>
    [Test]
    public void ADecidedSkill_ShowsItsDecision_InAFinishedTurn()
    {
        using var ctx = Context();
        var turn = Made();
        var cut = ctx.Render<TurnView>(p => p.Add(x => x.Turn, turn).Add(x => x.Streaming, false));

        turn.DraftedSkills[0].Decision = SkillDecision.ThisChatOnly;
        cut.Render(p => p.Add(x => x.Turn, turn).Add(x => x.Streaming, false));

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll(".skill-card button"), Is.Empty);
            Assert.That(cut.Find(".skill-card").TextContent, Does.Contain(new ChatText().Approvals.KeptForThisChat));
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
