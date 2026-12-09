using LouisAgent.Choices;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Engines;
using LouisAgent.Core.Hosting.SessionLlms;

namespace LouisAgent.Core.Tests.Hosting.Engines;

/// <summary>
/// An engine reads the prompt files written for the model it runs on, the host's or the one a session names, and
/// a model with none reads the base files.
/// </summary>
public class ModelPromptFilesTests
{
    /// <summary>A factory over the test product on the host's model, with a small profile a session may name.</summary>
    private static AgentEngineFactory Factory(string? hostModel)
    {
        var options = new AgentOptions
        {
            WorkspaceRoot = TestPaths.RepoRoot,
            SkillsDirectory = TestPaths.Skills,
            DefaultVoice = "testprod/voice-en",
            RatesUrl = null,
        };
        var small = new SessionLlm("small", new FakeChatClient()) { Model = "tiny:1b" };
        var parts = new AgentEngineFactoryParts(new FakeChatClient(), options, new AgentEngineParts(new EngineLimits()))
        {
            Catalog = TestTools.Catalog,
            ModelName = hostModel,
            SessionLlms = [small]
        };
        return new AgentEngineFactory(parts);
    }

    /// <summary>
    /// On a host whose model has its own files, the engine reads them, and the skill they leave out takes ReadSkill
    /// with it.
    /// </summary>
    [Test]
    public void TheHostsModel_ReadsItsOwnFiles()
    {
        var engine = Factory("tiny:1b").GetOrCreate([TestToolset.Web.Wire()]);

        Assert.That(engine.SkillDocumentation, Does.Contain("Keep it short.").And.Contain("Two sentences."));
        Assert.That(engine.Tools.Select(t => t.Name), Does.Not.Contain("ReadSkill"));
    }

    /// <summary>
    /// A session that names the small profile reads its files, while the host's own model reads the base.
    /// </summary>
    [Test]
    public void ASessionsModel_ReadsItsOwnFiles_AndTheHostsTheBase()
    {
        var factory = Factory("claude-haiku-5-5");

        var small = factory.GetOrCreate([TestToolset.Web.Wire()], llm: "small");
        var host = factory.GetOrCreate([TestToolset.Web.Wire()]);

        Assert.That(small.SkillDocumentation, Does.Contain("Keep it short."));
        Assert.That(host.SkillDocumentation, Does.Not.Contain("Keep it short.").And.Contain("three short sentences"));
        Assert.That(host.Tools.Select(t => t.Name), Does.Contain("ReadSkill"));
    }
}
