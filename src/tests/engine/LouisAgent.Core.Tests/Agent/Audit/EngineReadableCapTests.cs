using LouisAgent.Core.Agent;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting.Providers;

namespace LouisAgent.Core.Tests.Agent.Audit;

/// <summary>
/// The audit's readable cap holds on every engine, limits made in code too: a host may lower it, never raise it,
/// and a value out of range stops the engine from being built, naming the setting.
/// </summary>
public class EngineReadableCapTests
{
    /// <summary>A cap of none, or above the most a host may keep, is refused when the engine is built.</summary>
    [TestCase(0)]
    [TestCase(HostLimits.MostAuditReadableCharacters + 1)]
    [TestCase(100_000)]
    public void ACapOutOfRange_StopsTheEngine_NamingTheSetting(int cap) =>
        Assert.That(() => Build(cap),
            Throws.InvalidOperationException.With.Message.Contains("Limits:Host:AuditReadableCharacters")
                .And.Message.Contains($"1 to {HostLimits.MostAuditReadableCharacters}"));

    /// <summary>A cap from one to the most a host may keep builds.</summary>
    [TestCase(1)]
    [TestCase(12)]
    [TestCase(HostLimits.MostAuditReadableCharacters)]
    public void ACapInRange_Builds(int cap) => Assert.That(() => Build(cap), Throws.Nothing);

    /// <summary>An engine built as another agent on core builds one, with limits made in code.</summary>
    private static AgentEngine Build(int cap)
    {
        var options = new AgentOptions { WorkspaceRoot = Environment.CurrentDirectory };
        var limits = new EngineLimits { Host = new HostLimits { AuditReadableCharacters = cap } };
        return AgentEngine.CreateBuilder(new CompositeSkillProvider(), new FakeChatClient(), options, limits).Build();
    }
}
