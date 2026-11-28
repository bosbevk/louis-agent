using LouisAgent.Web.Chats;
using LouisAgent.Web.Controls.Turns;
using LouisAgent.Web.Text;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Tests.Controls.Turns;

/// <summary>
/// The delegation card: the cook's card from the recorded turn, done, pinned to a golden file; and the states a card
/// goes through (running, done, failed) as the chat draws them.
/// </summary>
public class DelegationCardTests
{
    /// <summary>The cook's call in the recorded turn, and what its card reads from it.</summary>
    private static (Block Block, Delegation Delegation) TheCooksCall(Turn turn)
    {
        var block = turn.Blocks.Single(b => b.ToolName == Delegation.AskToolName);
        return (block, Delegation.From(block)!);
    }

    /// <summary>The cook's finished card matches the golden file.</summary>
    [Test]
    public async Task TheCooksCard_Done_MatchesTheGoldenFile()
    {
        var (block, delegation) = TheCooksCall(await SessionStreamFixture.ReplayAsync());
        await using var ctx = new BunitContext();
        ctx.Services.AddSingleton(new ChatText());

        var cut = ctx.Render<DelegationCard>(p => p.Add(x => x.Delegation, delegation).Add(x => x.Block, block));

        Assert.That(cut.Find("details.delegation").ClassList, Does.Contain("done"));
        Assert.That(cut.Find(".delegation-agent strong").TextContent, Is.EqualTo(SessionStreamFixture.CookAddress),
            "the role, as the user thinks of it");
        Snapshots.Match("Controls/Turns/DelegationCard.html", cut.Markup);
    }

    /// <summary>
    /// The card for the recorded ask (F127.3.1): done, named for the business the guide asked, and pinned to a golden
    /// file.
    /// </summary>
    [Test]
    public async Task TheAskedBusinesssCard_Done_MatchesTheGoldenFile()
    {
        var turn = await SessionStreamFixture.ReplayAskAsync();
        var block = turn.Blocks.Single(b => b.ToolName == Delegation.AskToolName);
        await using var ctx = new BunitContext();
        ctx.Services.AddSingleton(new ChatText());

        var cut = ctx.Render<DelegationCard>(p =>
            p.Add(x => x.Delegation, Delegation.From(block)!).Add(x => x.Block, block));

        Assert.That(cut.Find("details.delegation").ClassList, Does.Contain("done"));
        Assert.That(cut.Find(".delegation-agent strong").TextContent, Is.EqualTo("seemeeu-guesthouse"),
            "the address, as the guide asked it");
        Snapshots.Match("Controls/Turns/DelegationCard.ask.html", cut.Markup);
    }

    /// <summary>A running card is open and says it's working.</summary>
    [Test]
    public async Task ARunningCard_IsOpen_AndSaysItIsWorking()
    {
        var (block, _) = TheCooksCall(await SessionStreamFixture.ReplayAsync());
        block.ToolResult = null;
        var delegation = Delegation.From(block)!;
        await using var ctx = new BunitContext();
        ctx.Services.AddSingleton(new ChatText());

        var cut = ctx.Render<DelegationCard>(p =>
            p.Add(x => x.Delegation, delegation).Add(x => x.Block, block).Add(x => x.Streaming, true));

        Assert.That(cut.Find("details.delegation").ClassList, Does.Contain("running"));
        Assert.That(cut.Find("details.delegation").HasAttribute("open"), Is.True);
        Assert.That(cut.Find(".delegation-status").TextContent, Is.EqualTo("Working"));
        Assert.That(cut.FindAll(".delegation-cost"), Is.Empty, "the cost comes with the rolled-up line");
    }

    /// <summary>A failed call is marked failed, with the error.</summary>
    [Test]
    public void AFailedCall_IsMarkedFailed_WithTheError()
    {
        var block = new Block
        {
            Kind = BlockKind.Tool,
            ToolUseId = "call_1",
            ToolName = Delegation.AskToolName,
            ToolInput = $$"""{"address":"{{SessionStreamFixture.CookAddress}}","message":"Kook"}""",
            ToolResult = "Error: no peer named puls",
            ToolFailed = true
        };
        using var ctx = new BunitContext();
        ctx.Services.AddSingleton(new ChatText());

        var cut = ctx.Render<DelegationCard>(p =>
            p.Add(x => x.Delegation, Delegation.From(block)!).Add(x => x.Block, block));

        Assert.That(cut.Find("details.delegation").ClassList, Does.Contain("failed"));
        Assert.That(cut.Find(".delegation-status").TextContent, Is.EqualTo("Failed"));
        Assert.That(cut.Find(".delegation-answer").TextContent, Does.Contain("Error: no peer named puls"));
    }

    /// <summary>
    /// A lookup agent's card (CL68.3, ADR 0021: was the lookup agent's) is marked and labelled as one, with "l" in its
    /// avatar.
    /// </summary>
    [Test]
    public void ALookupAgentsCard_SaysLookupAgent()
    {
        using var ctx = new BunitContext();
        ctx.Services.AddSingleton(new ChatText());
        var lookup = new Delegation("sample", ["WebSearch"], "The price of rice", "R24,99", false, null,
            "sample.lookup", Lookup: true, Llm: "ollama-puls");

        var call = new Block
        {
            Kind = BlockKind.Tool,
            ToolName = Delegation.AskToolName,
            ToolResult = "R24,99"
        };

        var cut = ctx.Render<DelegationCard>(p => p.Add(x => x.Delegation, lookup).Add(x => x.Block, call));

        Assert.That(cut.Find("details.delegation").ClassList, Does.Contain("lookup"));
        Assert.That(cut.Find(".delegation-agent").TextContent, Does.StartWith("Lookup agent"));
        Assert.That(cut.Find(".delegation-avatar").TextContent.Trim(), Is.EqualTo("l"));
    }
}
