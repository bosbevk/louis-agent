using LouisAgent.Choices;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Hosting.Engines;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Prompting.Providers;
using LouisAgent.Core.Usage.Records;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Hosting;

/// <summary>
/// How the factory keeps its engines, held before its structure changes: one engine per profile, built once however
/// many ask at once; a build that fails is kept, so the next request fails the same way without building again; two
/// profiles' engines are apart but record into the instance's one ledger; and an engine the cache dropped keeps
/// working for whoever holds it.
/// </summary>
public class AgentEngineFactoryCacheTests
{
    /// <summary>How many times the counted toolset's tools were made, one for each engine built with it.</summary>
    private int _builds;

    /// <summary>
    /// Counts from nothing for each test: NUnit runs every test of a class on one instance, so a field would carry
    /// the counts of the tests before it.
    /// </summary>
    [SetUp]
    public void CountFromNothing() => _builds = 0;

    /// <summary>Settings over the repo, its skills and no rates download.</summary>
    private static AgentOptions Options() => new()
    {
        WorkspaceRoot = TestPaths.RepoRoot,
        SkillsDirectory = TestPaths.Skills,
        DefaultVoice = "testprod/voice-en",
        RatesUrl = null
    };

    /// <summary>
    /// A catalogue whose files toolset counts each build, or fails it, beside the fake git toolset; the toolsets keep
    /// the names the test prompts were registered under, so their guides are found.
    /// </summary>
    private AgentCatalog Catalog(bool failing = false)
    {
        var files = FakePack.Toolset(TestToolset.Files.Wire(), typeof(FakeFileTools), context =>
        {
            Interlocked.Increment(ref _builds);
            if (failing) throw new InvalidOperationException("the files toolset could not be built");
            return [new FakeFileTools(context.WorkspaceRoot)];
        });
        var git = FakePack.Toolset(TestToolset.Git.Wire(), typeof(FakeGitTools), _ => [new FakeGitTools()]);
        return new AgentCatalog([], [new FakePack("counted", [files, git])]);
    }

    /// <summary>The model's answer to anything.</summary>
    private static ChatResponse Hello() => new(new ChatMessage(ChatRole.Assistant, "Hello."));

    /// <summary>A factory over that catalogue, on a model that answers twice, writing to the ledger given.</summary>
    private AgentEngineFactory Factory(bool failing = false, int? capacity = null, ListUsageSink? ledger = null)
    {
        var limits = new EngineLimits();
        if (capacity is { } engines) limits.Host.Engines = engines;
        var defaults = new AgentEngineParts(limits) { UsageSink = ledger };
        var parts = new AgentEngineFactoryParts(new FakeChatClient(_ => Hello(), _ => Hello()), Options(), defaults)
        {
            Catalog = Catalog(failing)
        };
        return new AgentEngineFactory(parts);
    }

    /// <summary>Twenty requests at once for one profile get one engine, built once.</summary>
    [Test]
    public void TwentyRequestsAtOnce_ForOneProfile_BuildItOnce()
    {
        var factory = Factory();

        var engines = Enumerable.Range(0, 20).AsParallel().WithDegreeOfParallelism(20)
            .Select(_ => factory.GetOrCreate([TestToolset.Files.Wire()])).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(engines.Distinct().Count(), Is.EqualTo(1), "every request got the one engine");
            Assert.That(_builds, Is.EqualTo(1), "the profile was built once");
            Assert.That(factory.Profiles, Is.EqualTo(new[] { TestToolset.Files.Wire() }));
        });
    }

    /// <summary>
    /// A build that fails is kept: the next request for that profile fails with the same error, and nothing is built
    /// again.
    /// </summary>
    [Test]
    public void AFailedBuild_IsKept_AndTheNextRequestFailsTheSameWay_WithoutBuildingAgain()
    {
        var factory = Factory(failing: true);

        var first = Assert.Throws<InvalidOperationException>(() => factory.GetOrCreate([TestToolset.Files.Wire()]));
        var second = Assert.Throws<InvalidOperationException>(() => factory.GetOrCreate([TestToolset.Files.Wire()]));

        Assert.Multiple(() =>
        {
            Assert.That(second, Is.SameAs(first), "the kept error, not a new one");
            Assert.That(_builds, Is.EqualTo(1), "nothing was built again");
            Assert.That(factory.Profiles, Is.EqualTo(new[] { TestToolset.Files.Wire() }), "the profile stays");
        });
    }

    /// <summary>Two profiles' engines are apart, each with its tools, writing to the instance's one ledger.</summary>
    [Test]
    public async Task TwoProfiles_AreApart_ButShareTheInstancesLedger()
    {
        var ledger = new ListUsageSink();
        var factory = Factory(ledger: ledger);

        var files = factory.GetOrCreate([TestToolset.Files.Wire()]);
        var git = factory.GetOrCreate([TestToolset.Git.Wire()]);
        using (UsageScope.Begin())
        {
            await files.ProcessPromptAsync(files.StartConversation(), "hi");
            await git.ProcessPromptAsync(git.StartConversation(), "hi");
        }

        Assert.Multiple(() =>
        {
            Assert.That(files, Is.Not.SameAs(git));
            Assert.That(files.Tools, Is.Not.SameAs(git.Tools));
            Assert.That(files.Tools.Select(tool => tool.Name), Does.Contain("ReadWorkspaceFile")
                .And.Not.Contain("GetStatus"));
            Assert.That(git.Tools.Select(tool => tool.Name), Does.Contain("GetStatus")
                .And.Not.Contain("ReadWorkspaceFile"));
            Assert.That(ledger.Records, Has.Count.EqualTo(2), "both engines wrote to the one ledger");
        });
    }

    /// <summary>An engine the full cache dropped keeps answering for whoever holds it, and is never disposed.</summary>
    [Test]
    public async Task AnEngineTheCacheDropped_KeepsWorkingForItsHolder()
    {
        var factory = Factory(capacity: 1);
        var files = factory.GetOrCreate([TestToolset.Files.Wire()]);

        factory.GetOrCreate([TestToolset.Git.Wire()]);
        string answer = await files.ProcessPromptAsync(files.StartConversation(), "hi");

        Assert.Multiple(() =>
        {
            Assert.That(factory.Profiles, Is.EqualTo(new[] { TestToolset.Git.Wire() }), "files was dropped");
            Assert.That(answer, Is.EqualTo("Hello."));
            Assert.That(files, Is.Not.InstanceOf<IDisposable>(), "no engine holds anything to dispose");
        });
    }
}
