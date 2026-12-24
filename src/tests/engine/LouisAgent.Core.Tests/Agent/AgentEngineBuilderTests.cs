using LouisAgent.Abstractions.Packs.Toolsets;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Config;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Prompting.Providers;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Agent;

/// <summary>
/// An engine is made only through its builder, from the three things every agent needs, its skills, its model and its
/// settings, and a call for each other part; a part not called keeps its default, so a builder with no calls makes the
/// same engine as parts with nothing set.
/// </summary>
public class AgentEngineBuilderTests
{
    /// <summary>Settings over this folder.</summary>
    private static readonly AgentOptions Options = new() { WorkspaceRoot = Environment.CurrentDirectory };

    /// <summary>
    /// Outside core and the projects it opens its internals to, the builder is the only way to make an engine.
    /// </summary>
    [Test]
    public void AnEngine_IsMadeOnlyThroughItsBuilder()
    {
        Assert.That(typeof(AgentEngine).GetConstructors(), Is.Empty, "a public constructor of AgentEngine");
    }

    /// <summary>
    /// With no calls, the engine is one of parts with nothing set: its tools, its name, its thinking and the rest.
    /// </summary>
    [Test]
    public void ABuilderWithNoCalls_MakesTheConstructorsEngine()
    {
        var skills = new CompositeSkillProvider();

        var built = AgentEngine.CreateBuilder(skills, new FakeChatClient(), Options, new EngineLimits()).Build();
        var constructed =
            new AgentEngine(skills, new FakeChatClient(), Options, new AgentEngineParts(new EngineLimits()));

        Assert.Multiple(() =>
        {
            Assert.That((built.SupportsTools, built.RecordsUsage, built.Name, built.Thinking),
                Is.EqualTo(
                    (constructed.SupportsTools, constructed.RecordsUsage, constructed.Name, constructed.Thinking)));
            Assert.That(built.Tools.Select(t => t.Name), Is.EqualTo(constructed.Tools.Select(t => t.Name)));
        });
    }

    /// <summary>
    /// The engine names the account its children run as, the one its settings name, so a host's own process on the
    /// workspace can run as it too.
    /// </summary>
    [Test]
    public void AnEngine_NamesTheAccountItsChildrenRunAs()
    {
        var options = new AgentOptions { WorkspaceRoot = Environment.CurrentDirectory };
        options.Scripts.RunAs = "skill-runner";

        var engine = AgentEngine
            .CreateBuilder(new CompositeSkillProvider(), new FakeChatClient(), options, new EngineLimits()).Build();

        Assert.That(engine.ChildAccount, Is.EqualTo(new ChildAccount("skill-runner")));
    }

    /// <summary>An engine given no name takes the host's service name, as the constructor's does.</summary>
    [Test]
    public void AnEngineWithoutAName_TakesTheServiceName()
    {
        var engine = AgentEngine
            .CreateBuilder(new CompositeSkillProvider(), new FakeChatClient(), Options, new EngineLimits()).Build();

        Assert.That(engine.Name, Is.EqualTo(AgentLogging.ServiceName));
    }

    /// <summary>Each part called is the engine's.</summary>
    [Test]
    public void EachPartCalled_IsTheEngines()
    {
        var engine = AgentEngine
            .CreateBuilder(new CompositeSkillProvider(), new FakeChatClient(), Options, new EngineLimits())
            .WithSupportsTools(false)
            .WithName("reviewer")
            .WithThinking(ReasoningEffort.Medium)
            .WithSkillsDirectory("skills-here")
            .Build();

        Assert.That((engine.SupportsTools, engine.Name, engine.Thinking, engine.SkillsDirectory),
            Is.EqualTo((false, "reviewer", (ReasoningEffort?)ReasoningEffort.Medium, "skills-here")));
    }

    /// <summary>What the toolsets say about themselves ends the list a person who types /tools reads.</summary>
    [Test]
    public async Task AnEngineGivenToolsetNotes_ShowsThemLast()
    {
        var away = new ToolsetReason("The gate is dark", IsOff: true);
        var engine = AgentEngine
            .CreateBuilder(new CompositeSkillProvider(), new FakeChatClient(), Options, new EngineLimits())
            .WithToolsetNotes(() => [away]).Build();

        string? reply = await engine.HandleUserCommandAsync("/tools");

        Assert.That(reply, Does.EndWith("\n\nOff now: The gate is dark."));
    }

    /// <summary>A builder keeps nothing of what it built: building twice makes two engines of the same parts.</summary>
    [Test]
    public void BuildingTwice_MakesTwoEngines()
    {
        var builder = AgentEngine
            .CreateBuilder(new CompositeSkillProvider(), new FakeChatClient(), Options, new EngineLimits())
            .WithName("same-parts");

        var first = builder.Build();
        var second = builder.Build();

        Assert.That((ReferenceEquals(first, second), second.Name), Is.EqualTo((false, first.Name)));
    }

    /// <summary>An engine can't be built without its skills or its model.</summary>
    [Test]
    public void ABuilderWithoutSkillsOrAModel_IsRefused()
    {
        var model = new FakeChatClient();
        var skills = new CompositeSkillProvider();

        Assert.Multiple(() =>
        {
            Assert.That(() => AgentEngine.CreateBuilder(null!, model, Options, new EngineLimits()),
                Throws.ArgumentNullException);
            Assert.That(() => AgentEngine.CreateBuilder(skills, null!, Options, new EngineLimits()),
                Throws.ArgumentNullException);
        });
    }
}
