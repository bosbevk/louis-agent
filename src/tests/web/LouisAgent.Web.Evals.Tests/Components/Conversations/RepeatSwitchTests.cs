using LouisAgent.Evals.Contracts.Grading;
using LouisAgent.Evals.Contracts.Runs;
using LouisAgent.Evals.Contracts.Transcripts;
using LouisAgent.Web.Evals.Client.Addresses;
using LouisAgent.Web.Evals.Components.Conversations;

namespace LouisAgent.Web.Evals.Tests.Components.Conversations;

/// <summary>The repeat switch links each repeat where the page that draws it says, whichever page that is.</summary>
public class RepeatSwitchTests
{
    /// <summary>Each repeat is a link at the address the page handed down for that repeat.</summary>
    [Test]
    public void EachRepeat_LinksWhereTheAddressesItIsHandedSay()
    {
        using var ctx = new BunitContext();
        IRunAddresses addresses = new RunAddressFake();
        var conversation = new ConversationRun("guide-what-is", 2, [Repeat(1), Repeat(2)]);

        var repeats = ctx.Render<RepeatSwitch>(parameters => parameters.AddCascadingValue(addresses)
            .Add(p => p.Conversation, conversation).Add(p => p.Open, 1));

        var links = repeats.FindAll("a").Select(link => link.GetAttribute("href"));
        Assert.That(links, Is.EqualTo(new[] { "/somewhere/guide-what-is/1", "/somewhere/guide-what-is/2" }));
    }

    /// <summary>A repeat of one turn whose one fact is met.</summary>
    private static RepeatRun Repeat(int number)
    {
        var transcript = new TurnTranscript("Hi?", "Hello.", [], TimeSpan.FromSeconds(3));
        return new RepeatRun(number, [new TurnRun(transcript, [new Mark("no-error", true, "Why.")], [], null, null)]);
    }
}
