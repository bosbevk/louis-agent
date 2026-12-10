using LouisAgent.Web.Evals.Client;
using LouisAgent.Web.Evals.Client.Addresses;

namespace LouisAgent.Web.Evals.Tests.Client.Addresses;

/// <summary>The admin's run pages link a conversation and its repeats at the admin's own addresses.</summary>
public class AdminRunAddressesTests
{
    private const string Eval = "guide";
    private const string Run = "20261123-063633-guide";

    /// <summary>A conversation's page, without a repeat and at one, is the admin's address for that run.</summary>
    [Test]
    public void AConversation_IsLinkedAtTheAdminsAddress()
    {
        IRunAddresses addresses = new AdminRunAddresses(Eval, Run);

        Assert.That(addresses.ConversationPageOf("guide-what-is"),
            Is.EqualTo(EvalAddress.ConversationPageOf(Eval, Run, "guide-what-is")));
        Assert.That(addresses.ConversationPageOf("guide-what-is", 2),
            Is.EqualTo(EvalAddress.ConversationPageOf(Eval, Run, "guide-what-is", 2)));
    }
}
