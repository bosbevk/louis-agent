using LouisAgent.Choices;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Agent.Toolsets;
using LouisAgent.Core.Config;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Engines;
using LouisAgent.Core.Prompting;

namespace LouisAgent.Core.Tests.Hosting;

/// <summary>
/// A session gets ReadSkill only when its identity has a skill to read on demand (ADR 0114), so no other session is
/// told of a tool it has no use for.
/// </summary>
public class AgentEngineFactorySkillsTests
{
    /// <summary>A factory over the test product, whose voice has an on-demand skill beside it.</summary>
    private static AgentEngineFactory Factory()
    {
        var options = new AgentOptions
        {
            WorkspaceRoot = TestPaths.RepoRoot,
            SkillsDirectory = TestPaths.Skills,
            DefaultVoice = "testprod/voice-en",
            RatesUrl = null,
        };
        var parts = new AgentEngineFactoryParts(new FakeChatClient(), options, new AgentEngineParts(new EngineLimits()))
        {
            Catalog = TestTools.Catalog
        };
        return new AgentEngineFactory(parts);
    }

    /// <summary>A session of the identity's mode, named or its default, can read its skills.</summary>
    [TestCase("testprod/voice-af")]
    [TestCase(null)]
    public void AModeWithOnDemandSkills_HasReadSkill(string? mode) =>
        Assert.That(Factory().GetOrCreate([TestToolset.Web.Wire()], mode).Tools.Select(t => t.Name),
            Does.Contain("ReadSkill"));

    /// <summary>A subagent is no identity's voice, so it has none to read.</summary>
    [Test]
    public void ASubagent_HasNoReadSkill() =>
        Assert.That(Factory().GetOrCreate([TestToolset.Web.Wire()], "testprod.researcher", RoleLevel.Subagent)
            .Tools.Select(t => t.Name), Does.Not.Contain("ReadSkill"));
}
