using LouisAgent.Abstractions.Packs;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.SessionLlms;
using LouisAgent.Core.Llm;
using LouisAgent.Core.Llm.UsageMapping;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Prompting;
using LouisAgent.Core.Tests.Config.Settings;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Hosting.SessionLlms;

/// <summary>
/// A host reads the pair every voice in its catalogue names when it starts, so a voice naming a pair the host doesn't
/// run stops it there, not at the first ask of that agent.
/// </summary>
[NonParallelizable]
public class VoicePairsAtStartTests
{
    /// <summary>
    /// The test product's roles as the tests registered them: its researcher names <c>qwen at off</c>, its Afrikaans
    /// voice <c>haiku at low</c>.
    /// </summary>
    private static readonly IAgentIdentity TestProduct = new FakeIdentity("testprod", voice: "testprod/voice-en",
        provider: SkillFileSource.Providers.Single(provider =>
            SkillFileSource.FilesOf(provider).Contains("agents/testprod/voice-en.md")));

    /// <summary>Puts the logging back after each test, since a host configures it for the whole process.</summary>
    [TearDown]
    public void TearDown() => AgentLogging.Configure(null);

    /// <summary>A host that names no profile offers no pair, so the test product's voices stop it, each named.</summary>
    [Test]
    public void AHostWithoutTheVoicesPairs_StopsAtStart_NamingTheFileAndPair()
    {
        var ex = Assert.Throws<SessionLlmException>(() => Build(BoundSettings.Llm()))!;

        Assert.That(ex.Message, Does.Contain("agents/testprod/").And.Contain(" at ").And.Contain("none"));
    }

    /// <summary>A host that runs both pairs the test product's voices name starts.</summary>
    [Test]
    public void AHostWithTheVoicesPairs_Starts() =>
        Assert.DoesNotThrow(() => Build(BoundSettings.Llm(("Profile", "anthropic"),
            ("Profiles:anthropic:Alias", "haiku"), ("Profiles:anthropic:Thinking", "low"),
            ("Profiles:ollama:Provider", "ollama"), ("Profiles:ollama:Alias", "qwen"),
            ("Profiles:ollama:Thinking", "off"))));

    /// <summary>Builds a host on these models with the test product in its catalogue.</summary>
    private static void Build(LlmSettings llm) =>
        AgentHost.Build(new CoreSettings(TestPaths.Agent(), llm, new EngineLimits()), new NoModelFactory(),
            new AgentCatalog([TestProduct], []), InMemoryAuditSink.Services);

    /// <summary>A client factory that hands back a fake model, so no host here calls one.</summary>
    private sealed class NoModelFactory : ILlmClientFactory
    {
        /// <summary>The fake model, whatever is asked for.</summary>
        public IChatClient Create(LlmOptions options) => new FakeChatClient();

        /// <summary>The standard mapper, since nothing is recorded.</summary>
        public IUsageMapper CreateUsageMapper(LlmOptions options) => new StandardUsageMapper();
    }
}
