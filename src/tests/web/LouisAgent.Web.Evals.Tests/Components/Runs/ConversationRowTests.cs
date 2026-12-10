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

    /// <summary>A repeat of one turn whose one fact is met.</summary>
    private static RepeatRun Repeat()
    {
        var transcript = new TurnTranscript("Hi?", "Hello.", [], TimeSpan.FromSeconds(3));
        return new RepeatRun(1, [new TurnRun(transcript, [new Mark("no-error", true, "Why.")], [], null, null)]);
    }
}
