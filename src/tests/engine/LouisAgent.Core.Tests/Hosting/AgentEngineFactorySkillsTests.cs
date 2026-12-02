using LouisAgent.Abstractions.Prompts;
using LouisAgent.Choices;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Agent.Toolsets;
using LouisAgent.Core.Config;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Engines;
using LouisAgent.Core.Prompting;
using LouisAgent.Core.Prompting.Headers.Agent.Library.Owner;
using LouisAgent.Core.Prompting.Headers.Agent.Library.Remote;
using LouisAgent.SessionStream.Wire.Replies.Skills;
using LouisAgent.SessionStream.Wire.Requests.Skills;
using Microsoft.Extensions.AI;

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

    /// <summary>
    /// A host told who owns its skills reaches them through that owner; one told of none owns its skills folder.
    /// </summary>
    [Test]
    public void AHostWithASkillAuthority_ReachesItsSkillsThroughIt_AndOneWithout_OwnsThem()
    {
        var options = new AgentOptions
        {
            WorkspaceRoot = TestPaths.RepoRoot,
            SkillsDirectory = TestPaths.Skills,
            DefaultVoice = "testprod/voice-en",
            RatesUrl = null,
            SkillAuthority = "http://owner.test/"
        };
        var parts = new AgentEngineFactoryParts(new FakeChatClient(), options, new AgentEngineParts(new EngineLimits()))
        {
            Catalog = TestTools.Catalog
        };

        var remote = new AgentEngineFactory(parts).GetOrCreate([TestToolset.Web.Wire()]).Skills;
        var owned = Factory().GetOrCreate([TestToolset.Web.Wire()]).Skills;

        Assert.Multiple(() =>
        {
            Assert.That(remote, Is.TypeOf<RemoteSkillLibrary>());
            Assert.That(owned, Is.TypeOf<SkillLibrary>());
        });
    }

    /// <summary>
    /// A host that owns its skills plants its seed into a skills folder that has none, as it first reads it.
    /// </summary>
    [Test]
    public void AnOwnerWithASeed_PlantsItIntoAnEmptyFolder_AndListsItsSkills()
    {
        string seed = Directory.CreateTempSubdirectory("factory-seed-").FullName;
        string skills = Path.Combine(Directory.CreateTempSubdirectory("factory-live-").FullName,
                PromptFolder.Skills.Wire());
        try
        {
            Directory.CreateDirectory(Path.Combine(seed, "line-count", "scripts"));
            File.WriteAllText(Path.Combine(seed, "line-count", "SKILL.md"),
                "---\nname: line-count\ndescription: Counts.\nmetadata:\n  script: scripts/run.py\n---\n# Count\n");
            File.WriteAllText(Path.Combine(seed, "line-count", "parameters.schema.json"),
                """{ "type": "object", "properties": {} }""");
            File.WriteAllText(Path.Combine(seed, "line-count", "scripts", "run.py"), "print(1)");
            File.WriteAllText(Path.Combine(seed, ".seed"), "1\n");
            var options = new AgentOptions
            {
                WorkspaceRoot = TestPaths.RepoRoot,
                SkillsDirectory = skills,
                SkillsSeedDirectory = seed,
                DefaultVoice = "testprod/voice-en",
                RatesUrl = null
            };
            var parts = new AgentEngineFactoryParts(new FakeChatClient(), options,
                new AgentEngineParts(new EngineLimits()))
            {
                Catalog = TestTools.Catalog
            };

            var approved = new AgentEngineFactory(parts).GetOrCreate([TestToolset.Web.Wire()]).Skills.Approved;

            Assert.That(approved.Select(skill => skill.Name), Is.EqualTo(new[] { "line-count" }));
        }
        finally
        {
            Directory.Delete(seed, recursive: true);
            Directory.Delete(Path.GetDirectoryName(skills)!, recursive: true);
        }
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

    /// <summary>
    /// Two engines of one host share its skills library: a draft one of them approves is listed by the other at once,
    /// though the other read the folder before.
    /// </summary>
    [Test]
    public async Task TwoEnginesOfAHost_ShareItsSkills_SoAnApprovalReachesBoth()
    {
        string skills = Directory.CreateTempSubdirectory("factory-skills-").FullName;
        try
        {
            WriteDraft(skills, "line-count");
            var model = new FakeChatClient(_ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "ok")));
            var factory = Factory(skills, model);
            var first = factory.GetOrCreate([CoreToolset.Skills.Wire()]);
            var second = factory.GetOrCreate([CoreToolset.Skills.Wire(), TestToolset.Web.Wire()]);
            string hash = (await second.DraftHashAsync("line-count"))!;

            var receipt = await first.DecideSkillAsync(first.StartConversation(), "line-count",
                SkillDecision.Approved, hash);
            await second.ProcessPromptAsync(second.StartConversation(), "hi");

            Assert.Multiple(() =>
            {
                Assert.That(receipt.Status, Is.EqualTo(SkillDecisionStatus.Decided));
                Assert.That(model.ToolDescriptionsSent[0]["UseSkill"], Does.Contain("- line-count: Counts lines."));
            });
        }
        finally
        {
            Directory.Delete(skills, recursive: true);
        }
    }

    /// <summary>A factory over this skills folder, on this model, with no identity of its own.</summary>
    private static AgentEngineFactory Factory(string skills, IChatClient model)
    {
        var options = new AgentOptions
        {
            WorkspaceRoot = TestPaths.RepoRoot,
            SkillsDirectory = skills,
            RatesUrl = null
        };
        return new AgentEngineFactory(new AgentEngineFactoryParts(model, options,
            new AgentEngineParts(new EngineLimits()))
        { Catalog = TestTools.Catalog });
    }

    /// <summary>A waiting draft of this name, with a script and no parameters.</summary>
    private static void WriteDraft(string skills, string name)
    {
        string folder = Path.Combine(skills, "drafts", name);
        Directory.CreateDirectory(Path.Combine(folder, "scripts"));
        File.WriteAllText(Path.Combine(folder, "SKILL.md"),
            $"---\nname: {name}\ndescription: Counts lines.\nmetadata:\n  script: scripts/run.py\n---\nText.\n");
        File.WriteAllText(Path.Combine(folder, "scripts", "run.py"), "print(2)");
        File.WriteAllText(Path.Combine(folder, "parameters.schema.json"), """{ "type": "object", "properties": {} }""");
    }
}
