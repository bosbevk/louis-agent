using LouisAgent.Evals.Contracts.Grading;
using LouisAgent.Evals.Contracts.Runs;
using LouisAgent.Evals.Contracts.Transcripts;
using LouisAgent.Web.Evals.Client.Addresses;
using LouisAgent.Web.Evals.Components.Runs;

namespace LouisAgent.Web.Evals.Tests.Components.Runs;

/// <summary>A conversation's row links where the page that draws it says, whichever page that is.</summary>
public class ConversationRowTests
{
    /// <summary>The whole row links the conversation at the address the page handed down.</summary>
    [Test]
    public void TheRow_LinksWhereTheAddressesItIsHandedSay()
    {
        using var ctx = new BunitContext();
        IRunAddresses addresses = new RunAddressFake();
        var conversation = new ConversationRun("guide-what-is", 1, [Repeat()]);

        var row = ctx.Render<ConversationRow>(parameters => parameters.AddCascadingValue(addresses)
            .Add(p => p.Conversation, conversation));

        Assert.That(row.Find("a[data-part=conversation-row]").GetAttribute("href"),
            Is.EqualTo("/somewhere/guide-what-is"));
    }

    /// <summary>A conversation that passed only after a flip says a person flipped it, when no line is handed down.</summary>
    [Test]
    public void AFlippedConversation_WithNoLineHandedDown_SaysAPersonFlippedIt()
    {
        using var ctx = new BunitContext();
        var row = Render(ctx, new ConversationRun("guide-pricing", 1, [FlippedRepeat()]), null);

        Assert.That(row.Find("[data-part=conversation-flipped]").TextContent,
            Is.EqualTo("Passed after a person's flip"));
    }

    /// <summary>A conversation that passed only after a flip says the line its page handed down.</summary>
    [Test]
    public void AFlippedConversation_SaysTheLineItIsHanded()
    {
        using var ctx = new BunitContext();
        var row = Render(ctx, new ConversationRun("guide-pricing", 1, [FlippedRepeat()]), "Passed after your flip");

        Assert.That(row.Find("[data-part=conversation-flipped]").TextContent, Is.EqualTo("Passed after your flip"));
    }

    /// <summary>The row over a page's addresses, handed this flipped line or none.</summary>
    private static IRenderedComponent<ConversationRow> Render(BunitContext ctx, ConversationRun conversation,
        string? flippedLine)
    {
        IRunAddresses addresses = new RunAddressFake();
        return ctx.Render<ConversationRow>(parameters =>
        {
            parameters.AddCascadingValue(addresses).Add(p => p.Conversation, conversation);
            if (flippedLine is not null) parameters.Add(p => p.PassedAfterAFlipLine, flippedLine);
        });
    }

    /// <summary>A repeat of one turn whose one fact is met.</summary>
    private static RepeatRun Repeat()
    {
        var transcript = new TurnTranscript("Hi?", "Hello.", [], TimeSpan.FromSeconds(3));
        return new RepeatRun(1, [new TurnRun(transcript, [new Mark("no-error", true, "Why.")], [], null, null)]);
    }

    /// <summary>A repeat of one turn whose one criterion the judge missed and a person flipped to met.</summary>
    private static RepeatRun FlippedRepeat()
    {
        var transcript = new TurnTranscript("What does it cost?", "See the price.", [], TimeSpan.FromSeconds(3));
        var flip = new Flip(new DateTimeOffset(2026, 12, 9, 12, 0, 0, TimeSpan.Zero));
        var criterion = new Mark("Names the page", false, "It doesn't.") { Flip = flip };
        return new RepeatRun(1, [new TurnRun(transcript, [], [criterion], null, null)]);
    }
}
