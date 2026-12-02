using LouisAgent.Api.Config.Limits;
using LouisAgent.Api.Sessions;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Api.Sessions.Opening;
using LouisAgent.Choices;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Agent.Toolsets;
using LouisAgent.Core.Config;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Engines;

namespace LouisAgent.Api.Tests.Sessions;

/// <summary>
/// A role's prompt comes from the folder its file is in, the depth apart: a business asked by another agent opens one
/// level down in its own voice, with its own packs, and asks further only when it loads the agents toolset. Every
/// other mix of depth and folder is as before
/// (<c>AgentSessionsTests.ARole_OpensOnlyAtItsOwnLevel</c>).
/// </summary>
public class AskedVoiceTests
{
    /// <summary>
    /// Fresh sessions on a catalogue of the business and its one pack, with a model that's never called.
    /// </summary>
    private static AgentSessions Sessions()
    {
        var options = new AgentOptions
        {
            WorkspaceRoot = TestPaths.RepoRoot,
            AgentPeers = new Dictionary<string, Uri> { ["self"] = new("http://self.test/") }
        };
        var parts = new AgentEngineFactoryParts(new NoModel(), options, new AgentEngineParts(new EngineLimits()))
        {
            Catalog = new AgentCatalog([TestBusiness.Identity], [TestTools.CalculatorPack])
        };
        return new AgentSessions(new AgentEngineFactory(parts), new ApiLimits());
    }

    /// <summary>
    /// Asked at depth 1, the business opens in its voice from <c>agent/</c>, with its own pack, and nothing that
    /// delegates.
    /// </summary>
    [Test]
    public async Task AnIdentitysVoice_AskedAtDepthOne_OpensAsItsVoice_WithItsPacks()
    {
        var session =
            (await Sessions().CreateAsync(new SessionRequest(Depth: 1, Identity: TestBusiness.Identity.Name)));

        Assert.Multiple(() =>
        {
            Assert.That((session.Depth, session.Role), Is.EqualTo((1, "acme/voice")));
            Assert.That(session.Toolsets, Is.EqualTo(new[] { TestToolset.Calculator.Wire() }));
            Assert.That(session.Engine.SkillDocumentation, Does.Contain("# acme"), "its own voice");
            Assert.That(session.Engine.Tools.Select(tool => tool.Name), Has.None.EqualTo("AskAgent"));
        });
    }

    /// <summary>
    /// An asked agent may ask further when it is set up to, so any agent can call any other: one level down, the
    /// <c>agents</c> toolset loads.
    /// </summary>
    [Test]
    public async Task AnAskedAgent_MayAskFurther() =>
        Assert.That((await Sessions()
                .CreateAsync(new SessionRequest([CoreToolset.Agents.Wire()], Depth: 1,
                    Identity: TestBusiness.Identity.Name)))
            .Toolsets, Does.Contain(CoreToolset.Agents.Wire()));
}
