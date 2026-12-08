using LouisAgent.Core.Agent.Tools;
using LouisAgent.Core.Audit.Hashing;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Delegation.Agents;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Delegation;

/// <summary>
/// The delegation limits a tool's description tells the model are the host's: with today's values the words are
/// exactly as they were, so nothing the model reads moves, and a host that changes a limit has a description that
/// says its own number.
/// </summary>
public class StatedLimitsTests
{
    /// <summary>AskAgent's sentences on its limits, as the model has always read them.</summary>
    private const string TodaysAskLimits = """
                                           At most 3 asks per turn, 5 minutes each. A lookup agent's address ("acme.lookup") also takes one of your own tools, and answers once: at most 16 a user turn, 2 minutes each.
                                           """;

    /// <summary>The description the model reads of one tool, as the engine registers the object's tools.</summary>
    private static string DescriptionOf(object tools, string name)
    {
        var registry = new ToolRegistry(InMemoryAuditSink.Shared, AuditHashKey.Process, new HostLimits());
        registry.AddPublicMethods(tools);
        return registry.Live.OfType<AIFunction>().Single(tool => tool.Name == name).Description;
    }

    /// <summary>The ask tools with the limits given, on no peers.</summary>
    private static AskAgentTools AskTools(DelegationLimits limits) =>
        new(new Dictionary<string, Uri>(), [], "the-key", limits: limits);

    /// <summary>With today's limits, AskAgent says exactly what it always said.</summary>
    [Test]
    public void TodaysLimits_KeepAskAgentsWords() =>
        Assert.That(DescriptionOf(AskTools(new DelegationLimits()), "AskAgent"), Does.EndWith(TodaysAskLimits));

    /// <summary>With other limits, AskAgent says the host's numbers.</summary>
    [Test]
    public void OtherLimits_AreTheOnesAskAgentStates()
    {
        var limits = new DelegationLimits
        {
            AsksPerTurn = 2,
            PeerTimeout = TimeSpan.FromMinutes(10),
            LookupsPerTurn = 8,
            LookupTimeout = TimeSpan.FromSeconds(20)
        };

        string description = DescriptionOf(AskTools(limits), "AskAgent");

        Assert.That(description, Does.Contain("At most 2 asks per turn, 10 minutes each.")
            .And.Contain("at most 8 a user turn, 20 seconds each."));
    }

    /// <summary>ReadAgentWork says the host's length, today's in today's words.</summary>
    [TestCase(12_000, "The latest 12,000 characters when it is longer.")]
    [TestCase(5_000, "The latest 5,000 characters when it is longer.")]
    public void ReadAgentWork_StatesTheHostsLength(int characters, string said)
    {
        var limits = new DelegationLimits { ReadAgentWorkCharacters = characters };

        Assert.That(DescriptionOf(new AgentWorkTools(limits: limits), "ReadAgentWork"), Does.EndWith(said));
    }
}
