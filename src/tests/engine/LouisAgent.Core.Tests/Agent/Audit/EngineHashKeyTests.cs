using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Audit;
using LouisAgent.Core.Audit.Hashing;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Llm;
using LouisAgent.Core.Llm.UsageMapping;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Prompting.Providers;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Agent.Audit;

/// <summary>
/// An engine reads the audit's key from its own settings, once, and every tool it audits hashes under it: an engine
/// built the way another agent on core builds one, and one a host builds, alike.
/// </summary>
[NonParallelizable]
public class EngineHashKeyTests
{
    /// <summary>A configured key of 48 bytes, base64 as the setting holds it.</summary>
    private static readonly string Key =
        Convert.ToBase64String(Enumerable.Range(0, 48).Select(at => (byte)at).ToArray());

    /// <summary>Puts the logging back, since a host configures it for the whole process.</summary>
    [TearDown]
    public void TearDown() => AgentLogging.Configure(null);

    /// <summary>
    /// An engine from the builder, as another agent on core makes one, audits under the configured key.
    /// </summary>
    [Test]
    public void AnEngineFromItsBuilder_AuditsUnderTheConfiguredKey()
    {
        var options = new AgentOptions
        {
            WorkspaceRoot = Environment.CurrentDirectory,
            AuditHashKey = Key
        };

        var engine = AgentEngine.CreateBuilder(new CompositeSkillProvider(), new FakeChatClient(), options,
            new EngineLimits()).Build();

        Assert.That(KeyIdsOf(engine), Is.EqualTo(new[] { AuditHashKey.Of(options).Id }));
    }

    /// <summary>An engine a host builds audits under the key its settings name.</summary>
    [Test]
    public void AnEngineAHostBuilds_AuditsUnderTheConfiguredKey()
    {
        var agent = TestPaths.Agent();
        agent.AuditHashKey = Key;
        var settings = new CoreSettings(agent, new LlmSettings(), new EngineLimits());

        var host = AgentHost.Build(settings, new NoModelFactory(), services: InMemoryAuditSink.Services);

        Assert.That(KeyIdsOf(host.Engine), Is.EqualTo(new[] { AuditHashKey.Of(agent).Id }));
    }

    /// <summary>With no key set, two engines from one settings name the one process key.</summary>
    [Test]
    public void WithNoKey_TwoEnginesFromOneSettings_NameTheProcessKey()
    {
        var options = new AgentOptions { WorkspaceRoot = Environment.CurrentDirectory };

        var first = AgentEngine.CreateBuilder(new CompositeSkillProvider(), new FakeChatClient(), options,
            new EngineLimits()).Build();
        var second = AgentEngine.CreateBuilder(new CompositeSkillProvider(), new FakeChatClient(), options,
            new EngineLimits()).Build();

        Assert.That(KeyIdsOf(first).Concat(KeyIdsOf(second)).Distinct(),
            Is.EqualTo(new[] { AuditHashKey.Process.Id }));
    }

    /// <summary>The ids of the keys an engine's audited tools hash under, each once.</summary>
    private static string[] KeyIdsOf(AgentEngine engine) =>
        engine.Tools.OfType<AuditedTool>().Select(tool => tool.HashKey.Id).Distinct().ToArray();

    /// <summary>A client factory that hands back a fake model, so no host here calls one.</summary>
    private sealed class NoModelFactory : ILlmClientFactory
    {
        /// <summary>The fake model, whatever is asked for.</summary>
        public IChatClient Create(LlmOptions options) => new FakeChatClient();

        /// <summary>The standard mapper, since nothing is recorded.</summary>
        public IUsageMapper CreateUsageMapper(LlmOptions options) => new StandardUsageMapper();
    }
}
