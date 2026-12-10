using LouisAgent.Web.Evals.Client.Addresses;
using LouisAgent.Web.Evals.Public.Runs;

namespace LouisAgent.Web.Evals.Public.Tests.Runs;

/// <summary>The public run's pages link a conversation and its repeats under the site's own /evals.</summary>
public class PublicRunAddressesTests
{
    /// <summary>A conversation's page is under /evals/run, and a repeat's one level deeper.</summary>
    [Test]
    public void AConversation_IsLinkedUnderTheEvalsSection()
    {
        IRunAddresses addresses = new PublicRunAddresses();

        Assert.That(addresses.ConversationPageOf("guide-what-is"), Is.EqualTo("/evals/run/guide-what-is"));
        Assert.That(addresses.ConversationPageOf("guide-what-is", 2), Is.EqualTo("/evals/run/guide-what-is/2"));
    }

    /// <summary>A conversation's name is escaped, so it can't change the address's shape.</summary>
    [Test]
    public void AConversationsName_IsEscaped()
    {
        IRunAddresses addresses = new PublicRunAddresses();

        Assert.That(addresses.ConversationPageOf("a/b c"), Is.EqualTo("/evals/run/a%2Fb%20c"));
    }
}
