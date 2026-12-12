using LouisAgent.Choices;
using LouisAgent.Core.Hosting.SessionLlms;
using LouisAgent.Core.Agent.Toolsets;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Config.Models;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Engines;
using LouisAgent.Core.Prompting;
using Microsoft.Extensions.AI;
using LouisAgent.Core.Prompting.Roles;
using LouisAgent.Core.Sessions.Replay;
using LouisAgent.Core.Sessions.Replay.Store;
using LouisAgent.Core.Tests.Config.Settings;

namespace LouisAgent.Core.Tests.Hosting;

/// <summary>
/// One engine per toolset profile, cached by its normalised list, its role, level, model and tool, with only its tools
/// and its guides, and named for the agent it is.
/// </summary>
public class AgentEngineFactoryTests
{
    /// <summary>
    /// A factory over this model and settings, with the catalogue, cache size, profiles and pairs given, recording, as
    /// the host does, to the store its settings name.
    /// </summary>
    private static AgentEngineFactory FactoryOver(IChatClient model, AgentOptions options,
        AgentCatalog? catalog = null, int? capacity = null,
        IReadOnlyList<SessionLlm>? sessionLlms = null, ModelPairs? pairs = null)
    {
        var limits = new EngineLimits();
        if (capacity is { } engines) limits.Host.Engines = engines;
        var defaults = new AgentEngineParts(limits) { Audit = InMemoryAuditSink.Shared }
            .WithRecordings(ReplayStore.From(options));
        var parts = new AgentEngineFactoryParts(model, options, defaults)
        {
            Catalog = catalog ?? AgentCatalog.CoreOnly,
            SessionLlms = sessionLlms ?? []
        };
        if (pairs is not null) parts = parts with { Pairs = pairs };
        return new AgentEngineFactory(parts);
    }

    /// <summary>A host that runs haiku at low and also offers qwen at off, each profile with its alias.</summary>
    private static ModelPairs HaikuAndQwen() => BoundSettings.Llm(("Profile", "anthropic"),
        ("Profiles:anthropic:Alias", "haiku"), ("Profiles:anthropic:Thinking", "low"),
        ("Profiles:ollama:Provider", "ollama"), ("Profiles:ollama:Alias", "qwen")).Pairs();

    /// <summary>
    /// A factory on the host's own model with those two pairs, every profile loaded as a model a chat may name, as the
    /// host loads them.
    /// </summary>
    private static AgentEngineFactory PairedFactory(IChatClient own, IChatClient local) =>
        FactoryOver(own, Options(), TestTools.Catalog,
            sessionLlms: [new SessionLlm("anthropic", own), new SessionLlm("ollama", local)], pairs: HaikuAndQwen());

    /// <summary>Settings over the repo, its skills, a peer if given, and no rates download.</summary>
    private static AgentOptions Options(Uri? peer = null) => new()
    {
        WorkspaceRoot = TestPaths.RepoRoot,
        SkillsDirectory = TestPaths.Skills,
        DefaultVoice = "testprod/voice-en",
        AgentPeers = peer is null ? [] : new Dictionary<string, Uri> { ["coder"] = peer },
        RatesUrl = null
    };

    /// <summary>A factory on the fake model, with the cache size given.</summary>
    private static AgentEngineFactory Factory(int? capacity = null, Uri? peer = null) =>
        FactoryOver(new FakeChatClient(), Options(peer), TestTools.Catalog, capacity);

    /// <summary>The names of an engine's tools.</summary>
    private static string[] ListToolNames(AgentEngine engine) => engine.Tools.Select(t => t.Name).ToArray();

    /// <summary>
    /// A factory with only <paramref name="enabled"/> roles on; every one is built in.
    /// </summary>
    private static AgentEngineFactory FactoryEnabling(IReadOnlyList<string> enabled)
    {
        var options = Options();
        options.RolesEnabled = enabled;
        return FactoryOver(new FakeChatClient(), options, TestTools.Catalog);
    }

    /// <summary>Only the enabled roles are offered, per level, and one that isn't is refused before a build.</summary>
    [Test]
    public void OnlyTheEnabledRoles_AreOffered_AndAnotherIsRefused()
    {
        // A subagent can be switched off until it has passed a check like the cook's. The gate is a setting the API
        // enforces, so a prompt slip that names the researcher fails at the peer, not quietly.
        var factory = FactoryEnabling(["testprod/voice-af", "testprod.researcher"]);

        Assert.That(factory.AvailableRoles(RoleLevel.Agent), Is.EqualTo(new[] { "testprod/voice-af" }),
            "the other language is built in but off");
        Assert.That(factory.AvailableRoles(RoleLevel.Subagent), Is.EqualTo(new[] { "testprod.researcher" }),
            "another role is refused");

        var refused = Assert.Throws<RoleException>(() =>
            factory.GetOrCreate([TestToolset.Web.Wire()], "testprod-other", RoleLevel.Subagent))!;
        Assert.That(refused.Message, Does.Contain("testprod-other").And.EndWith("Available: testprod.researcher."),
            "named as unknown, with what's on");
        Assert.That(factory.Profiles, Is.Empty, "refused before anything is built");

        Assert.That(
            factory.GetOrCreate([TestToolset.Web.Wire()], "testprod.researcher", RoleLevel.Subagent)
                .SkillDocumentation, Does.Contain("Never invent a fact"));
    }

    /// <summary>
    /// An engine is named for the agent it is, so a trace tells Puls from its cook: a role's engine
    /// after its role, a session with none after the default mode.
    /// </summary>
    [Test]
    public void AnEngine_IsNamedForItsRole_OrTheDefaultMode()
    {
        var factory = FactoryEnabling(["testprod.researcher"]);

        var subagent = factory.GetOrCreate([TestToolset.Web.Wire()], "testprod.researcher", RoleLevel.Subagent);
        var mode = factory.GetOrCreate([TestToolset.Web.Wire()]);

        Assert.That((subagent.Name, mode.Name), Is.EqualTo(("testprod.researcher", factory.DefaultVoice)));
    }


    /// <summary>The tools' context holds a replay store only where a recording folder is set.</summary>
    [Test]
    public void TheContextHoldsAStoreOnlyWhereARecordingDirectoryIsSet()
    {
        // One store per process, built from the replay folder's setting in one place (ReplayStore.From) by the host,
        // and handed to the context with the engines' defaults.
        var without = FactoryOver(new FakeChatClient(), Options());
        var with = FactoryOver(new FakeChatClient(),
            new AgentOptions
            {
                WorkspaceRoot = TestPaths.RepoRoot,
                RatesUrl = null,
                ReplayDirectory = "/data/replay"
            });

        Assert.That(without.Context.Replay, Is.Null);
        Assert.That(with.Context.Replay, Is.Not.Null);
    }

    /// <summary>An engine's GetToday is recorded and replayed through the factory's one clock.</summary>
    [Test]
    public async Task TheEnginesGetToday_IsRecordedAndReplayedThroughTheFactorysClock()
    {
        // The defaults' one ReplayClock (so one per process) reaches the engine's own GetToday. A second factory over
        // the same folder stands in for a later process: it replays the saved time, not its own.
        string folder = Path.Combine(Path.GetTempPath(), $"louis-replay-{Guid.NewGuid():N}");
        try
        {
            AgentEngineFactory Factory() => FactoryOver(new FakeChatClient(),
                new AgentOptions
                {
                    WorkspaceRoot = TestPaths.RepoRoot,
                    RatesUrl = null,
                    ReplayDirectory = folder,
                    HostTimeZone = "Africa/Johannesburg"
                }, TestTools.Catalog);

            async Task<string> TodayAsync() =>
                (await Factory().GetOrCreate([TestToolset.Files.Wire()]).Tools
                    .OfType<AIFunction>().Single(t => t.Name == "GetToday")
                    .InvokeAsync(new AIFunctionArguments()))!.ToString()!;

            string recorded, replayed;
            using (SessionReplay.Use(new SessionReplay(WebReplayMode.Record, "t", Model: false)))
                recorded = await TodayAsync();
            using (SessionReplay.Use(new SessionReplay(WebReplayMode.Replay, "t", Model: false)))
                replayed = await TodayAsync();

            Assert.That(replayed, Is.EqualTo(recorded));
            Assert.That(File.ReadAllText(Directory.GetFiles(Path.Combine(folder, "trials")).Single()),
                Does.Contain("\"kind\":\"clock\""));
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>An engine's model answers are recorded and replayed through the factory's one store.</summary>
    [Test]
    public async Task TheEnginesModelAnswers_AreRecordedAndReplayedThroughTheFactorysStore()
    {
        // Every engine starts from the defaults' one store, so a recording run's answers replay on a later factory (a
        // later process) over the same folder, with a client that throws if the model is asked.
        string folder = Path.Combine(Path.GetTempPath(), $"louis-replay-{Guid.NewGuid():N}");
        try
        {
            AgentEngineFactory Factory(IChatClient client) =>
                FactoryOver(client,
                    new AgentOptions
                    {
                        WorkspaceRoot = TestPaths.RepoRoot,
                        RatesUrl = null,
                        ReplayDirectory = folder
                    });

            async Task<string> AskAsync(AgentEngineFactory factory)
            {
                var engine = factory.GetOrCreate([]);
                return await engine.ProcessPromptAsync(engine.StartConversation(), "hello");
            }

            string recorded, replayed;
            using (SessionReplay.Use(new SessionReplay(WebReplayMode.Record, "t", Model: false)))
                recorded = await AskAsync(Factory(new FakeChatClient(_ => Answer("recorded answer"))));
            var throwing = new FakeChatClient(_ => throw new InvalidOperationException("the model was called"));
            using (SessionReplay.Use(new SessionReplay(WebReplayMode.Replay, "t", Model: true)))
                replayed = await AskAsync(Factory(throwing));

            Assert.That((recorded, replayed), Is.EqualTo(("recorded answer", "recorded answer")));
            Assert.That(throwing.Requests, Is.Empty);
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>The model says something.</summary>
    private static ChatResponse Answer(string text) => new(new ChatMessage(ChatRole.Assistant, text));

    /// <summary>A session naming an LLM profile runs on its model; one naming none, on the instance's.</summary>
    [Test]
    public async Task ASessionNamingAnLlmProfile_RunsOnItsModel_AndOneWithout_OnTheInstances()
    {
        // One instance serves Haiku to the cook and a local model to a price lookup, so the model is chosen when a
        // session opens, not per container.
        var own = new FakeChatClient(_ => Answer("haiku"));
        var local = new FakeChatClient(_ => Answer("qwen"));
        var factory = FactoryOver(own, Options(), sessionLlms: [new SessionLlm("ollama-puls", local)]);

        var onLocal = factory.GetOrCreate([], llm: "ollama-puls");
        Assert.That(await onLocal.ProcessPromptAsync(onLocal.StartConversation(), "prices?"), Is.EqualTo("qwen"));
        var onOwn = factory.GetOrCreate([]);
        Assert.That(await onOwn.ProcessPromptAsync(onOwn.StartConversation(), "hello"), Is.EqualTo("haiku"));

        Assert.That((own.Requests.Count, local.Requests.Count), Is.EqualTo((1, 1)),
            "each request went to its own model");
        Assert.That(onLocal, Is.Not.SameAs(onOwn), "the profile is part of the engine's key");
        Assert.That(factory.Profiles, Does.Contain("|llm:ollama-puls"));
        Assert.That(factory.SessionLlms, Is.EqualTo(new[] { "ollama-puls" }));
    }

    /// <summary>An LLM profile the instance doesn't offer is refused, naming those it does, before a build.</summary>
    [Test]
    public void AnUnknownLlmProfile_IsRefused_BeforeAnythingIsBuilt()
    {
        var factory = FactoryOver(new FakeChatClient(), Options(),
            sessionLlms: [new SessionLlm("ollama-puls", new FakeChatClient())]);

        var refused = Assert.Throws<SessionLlmException>(() => factory.GetOrCreate([], llm: "gpt-local"))!;

        Assert.That(refused.Message, Does.Contain("gpt-local").And.Contain("ollama-puls"),
            "named, with what this instance has");
        Assert.That(factory.Profiles, Is.Empty);
    }

    /// <summary>A pair the host has opens on its profile's model.</summary>
    [Test]
    public async Task APair_OpensOnItsProfilesModel()
    {
        var factory = PairedFactory(new FakeChatClient(_ => Answer("haiku")), new FakeChatClient(_ => Answer("qwen")));

        string? profile = factory.Resolve(new ModelPair("qwen", ThinkingEffort.Off));
        var engine = factory.GetOrCreate([], llm: profile);
        string answer = await engine.ProcessPromptAsync(engine.StartConversation(), "prices?");

        Assert.That((profile, answer), Is.EqualTo(("ollama", "qwen")));
    }

    /// <summary>The host's own pair and no pair both run on the instance's one engine, keyed as before.</summary>
    [Test]
    public void TheDefaultPairAndNoPair_ShareTheInstancesOneEngine()
    {
        var factory = PairedFactory(new FakeChatClient(), new FakeChatClient());

        string? onDefault = factory.Resolve(new ModelPair("haiku", ThinkingEffort.Low));
        string? onNone = factory.Resolve(null);
        var engine = factory.GetOrCreate([TestToolset.Files.Wire()], llm: onDefault);

        Assert.Multiple(() =>
        {
            Assert.That(onDefault, Is.Null, "the default names no profile, so the key's LLM stays empty");
            Assert.That(onNone, Is.Null, "no pair names no profile either");
            Assert.That(factory.GetOrCreate([TestToolset.Files.Wire()], llm: onNone), Is.SameAs(engine));
            Assert.That(factory.Profiles, Is.EqualTo(new[] { TestToolset.Files.Wire() }), "the key reads as before");
        });
    }

    /// <summary>A pair the host doesn't have is refused, naming the host's pairs, and nothing is built.</summary>
    [Test]
    public void AnUnknownPair_IsRefused_WithTheHostsPairs_AndBuildsNothing()
    {
        var factory = PairedFactory(new FakeChatClient(), new FakeChatClient());
        var sonnet = new ModelPair("sonnet", ThinkingEffort.Low);

        var refused = Assert.Throws<SessionLlmException>(() => factory.GetOrCreate([], llm: factory.Resolve(sonnet)))!;

        Assert.That(refused.Message,
            Is.EqualTo("Unknown model pair 'sonnet at low'. Available: haiku at low (default), qwen at off."));
        Assert.That(factory.Profiles, Is.Empty);
    }

    /// <summary>
    /// A host that names no profile has no pair to offer, even with profiles listed, so every pair is refused,
    /// listing none.
    /// </summary>
    [Test]
    public void AHostWithNoNamedProfile_RefusesEveryPair_ListingNone()
    {
        var listedButNoneNamed = BoundSettings.Llm(("Profiles:anthropic:Alias", "haiku"),
            ("Profiles:anthropic:Thinking", "low")).Pairs();
        var factory = FactoryOver(new FakeChatClient(), Options(), pairs: listedButNoneNamed);
        var haiku = new ModelPair("haiku", ThinkingEffort.Low);

        var refused = Assert.Throws<SessionLlmException>(() => factory.Resolve(haiku))!;

        Assert.That(refused.Message, Is.EqualTo("Unknown model pair 'haiku at low'. Available: none."));
    }

    /// <summary>An empty list of enabled roles means every role is on.</summary>
    [Test]
    public void AnEmptyEnabledList_MeansEveryRole()
    {
        var factory = FactoryEnabling([]);

        Assert.That(factory.AvailableRoles(RoleLevel.Agent),
            Is.EqualTo(new[] { "testprod/voice-af", "testprod/voice-en" }));
        Assert.That(factory.DefaultVoice, Is.EqualTo("testprod/voice-en"), "GET /v1/roles' default");
        Assert.That(factory.AvailableRoles(RoleLevel.Subagent), Does.Contain("testprod.researcher"));
    }

    /// <summary>The enabled roles are read from the settings, trimmed, lower-cased and once each.</summary>
    [Test]
    public void TheEnabledList_IsRead_TrimmedAndLowercase()
    {
        var options = BoundSettings.Agent(("RolesEnabled:0", $" {SampleRole.Beta} "),
            ("RolesEnabled:1", SampleRole.Alpha.ToUpperInvariant()), ("RolesEnabled:2", SampleRole.Beta));

        Assert.That(options.RolesEnabled, Is.EqualTo(new[] { SampleRole.Beta, SampleRole.Alpha }));
        Assert.That(BoundSettings.Agent().RolesEnabled, Is.Empty);
    }

    /// <summary>The same toolsets in any order or case give the same engine, built once.</summary>
    [Test]
    public void TheSameList_InAnyOrderOrCase_GivesTheSameEngine()
    {
        var factory = Factory();

        var first = factory.GetOrCreate([TestToolset.Git.Wire(), TestToolset.Files.Wire()]);
        var second = factory.GetOrCreate(["Files", " git ", TestToolset.Files.Wire()]);

        Assert.That(second, Is.SameAs(first));
        Assert.That(factory.Profiles, Is.EqualTo(new[] { "files,git" }));
    }

    /// <summary>A role, or another level, is a profile of its own with its own prompt.</summary>
    [Test]
    public void ARole_IsItsOwnProfile_WithItsOwnPrompt()
    {
        // The same toolsets with another role, or at another level (no router below level 0), is another engine.
        var factory = Factory();

        var plain = factory.GetOrCreate([TestToolset.Files.Wire()]);
        var voiced = factory.GetOrCreate([TestToolset.Files.Wire()], "testprod/voice-af");
        var noRouter = factory.GetOrCreate([TestToolset.Files.Wire()], level: RoleLevel.Subagent);

        Assert.That(voiced, Is.Not.SameAs(plain));
        Assert.That(factory.GetOrCreate([TestToolset.Files.Wire()], "testprod/voice-af"), Is.SameAs(voiced));
        Assert.That(voiced.SkillDocumentation, Does.Contain("# Testprod - Stem").And.Not.Contain("# Testprod - Voice"));
        Assert.That(noRouter.SkillDocumentation, Does.Not.Contain("# Testprod - Routing"));
        Assert.That(plain.SkillDocumentation, Does.Contain("# Testprod - Routing"));
        Assert.That(factory.Profiles,
            Is.EquivalentTo(new[] { TestToolset.Files.Wire(), "files|testprod/voice-af", "files|subagent" }));
    }

    /// <summary>A role nobody knows is refused before anything is built.</summary>
    [Test]
    public void AnUnknownRole_IsRefused_BeforeAnythingIsBuilt()
    {
        var factory = Factory();

        Assert.Throws<RoleException>(() =>
            factory.GetOrCreate([TestToolset.Files.Wire()], "nobody-here"));
        Assert.That(factory.Profiles, Is.Empty);
    }

    /// <summary>Different toolsets give engines with different tools.</summary>
    [Test]
    public void DifferentLists_GiveDifferentTools()
    {
        var factory = Factory();

        var files = factory.GetOrCreate([TestToolset.Files.Wire()]);
        var git = factory.GetOrCreate([TestToolset.Git.Wire()]);

        Assert.That(ListToolNames(files), Does.Contain("ReadWorkspaceFile").And.Not.Contain("GetStatus"));
        Assert.That(ListToolNames(git), Does.Contain("GetStatus").And.Not.Contain("ReadWorkspaceFile"));
        Assert.That(ListToolNames(files), Does.Not.Contain("ExecuteSkill").And.Not.Contain("CreateSkill"),
            "no skills toolset, no self-extension");
    }

    /// <summary>The skills toolset brings the tools an agent extends itself with.</summary>
    [Test]
    public void TheSkillsToolset_AddsTheSelfExtensionTools()
    {
        Assert.That(ListToolNames(Factory().GetOrCreate([TestToolset.Files.Wire(), CoreToolset.Skills.Wire()])),
            Does.Contain("CreateSkill").And.Contain("UseSkill"));
    }

    /// <summary>An engine's prompt holds only its toolsets' guides, and a reload keeps them so.</summary>
    [Test]
    public async Task AnEngine_HasOnlyItsToolsetsGuides_AndReloadingKeepsThem()
    {
        var engine = Factory().GetOrCreate([TestToolset.Files.Wire(), CoreToolset.Skills.Wire()]);

        Assert.That(engine.SkillDocumentation, Does.Contain("# Files Skills").And.Not.Contain("# Python Skills"));
        await engine.ReloadSkillsAsync();
        Assert.That(engine.SkillDocumentation, Does.Contain("# Files Skills").And.Not.Contain("# Python Skills"));
    }

    /// <summary>A toolset nobody knows, or one whose settings aren't set, throws before anything is built.</summary>
    [Test]
    public void AnUnknownOrUnavailableToolset_ThrowsBeforeAnythingIsBuilt()
    {
        var factory = Factory();

        Assert.That(() => factory.GetOrCreate([TestToolset.Files.Wire(), "nope"]),
            Throws.TypeOf<ToolsetException>().With.Message.Contain("Valid names"));
        Assert.That(() => factory.GetOrCreate([CoreToolset.Agents.Wire()]),
            Throws.TypeOf<ToolsetException>().With.Message.Contain("Agent:AgentPeers"));
        Assert.That(factory.Profiles, Is.Empty);
    }

    /// <summary>A full cache drops the profile used least recently, never refusing the new one.</summary>
    [Test]
    public void AFullCache_DropsTheLeastRecentlyUsed_NotTheNewList()
    {
        // On a subagent the model chooses the lists; refusing the 17th would stop it until a restart.
        var factory = Factory(capacity: 2);
        var files = factory.GetOrCreate([TestToolset.Files.Wire()]);
        factory.GetOrCreate([TestToolset.Git.Wire()]);
        factory.GetOrCreate([TestToolset.Files.Wire()]); // files is now the more recent

        var dotnet = factory.GetOrCreate([TestToolset.DotNet.Wire()]);

        Assert.That(dotnet, Is.Not.Null);
        Assert.That(factory.Profiles, Is.EquivalentTo(new[] { TestToolset.Files.Wire(), TestToolset.DotNet.Wire() }),
            "git, the least recently used, went");
        Assert.That(factory.GetOrCreate([TestToolset.Files.Wire()]), Is.SameAs(files),
            "a kept profile is the same engine");
        Assert.That(factory.GetOrCreate([TestToolset.Git.Wire()]), Is.Not.Null, "a dropped one is built again");
    }

    /// <summary>The available toolsets are only those whose settings are all set.</summary>
    [Test]
    public void Available_ListsOnlyToolsetsWhoseSettingsAreSet()
    {
        Assert.That(Factory().Available,
            Does.Contain(TestToolset.Files.Wire()).And.Not.Contain(CoreToolset.Agents.Wire()));
        Assert.That(Factory(peer: new Uri("http://coder.test/")).Available,
            Does.Contain(CoreToolset.Agents.Wire()));
    }

    /// <summary>
    /// With no toolsets an engine has only the tools every session gets, and ReadSkill, since the test product has a
    /// skill to read on demand.
    /// </summary>
    [Test]
    public void NoToolsets_GivesOnlyTheEnginesOwnTools()
    {
        Assert.That(ListToolNames(Factory().GetOrCreate([])),
            Is.EquivalentTo(new[] { "GetToday", "ReadSkill" }));
    }

    /// <summary>
    /// A lookup agent's engine has its one tool and its role on the lookup agent base, no guide and no router, under a
    /// key of its own.
    /// </summary>
    [Test]
    public void ALookupAgentsEngine_HasOneTool_TheRoleOnTheBase_NoGuides_AndItsOwnKey()
    {
        // A subagent hands a lookup agent one task and one of its own tools: the engine is the role on the lookup agent
        // base with that one tool, no toolset guide and no router, so a 4B model reads a prompt it
        // can follow.
        var factory = Factory();

        var lookup = factory.GetOrCreate([TestToolset.Web.Wire()], "testprod.lookup", RoleLevel.Lookup,
            tool: "FetchUrl");

        Assert.That(ListToolNames(lookup), Is.EqualTo(new[] { "FetchUrl" }),
            "one tool: no clock, no WebSearch");
        Assert.That(lookup.SkillDocumentation, Does.Contain("# Testprod lookup agent: Lookup").And
            .Contain("You are a **lookup agent**")
            .And.Not.Contain("# Web Skills").And.Not.Contain("# Testprod - Routing"));
        Assert.That(factory.Profiles, Is.EqualTo(new[] { "web|testprod.lookup|lookup|tool:FetchUrl" }));
        Assert.That(
            factory.GetOrCreate([TestToolset.Web.Wire()], "testprod.lookup", RoleLevel.Lookup, tool: "FetchUrl"),
            Is.SameAs(lookup));
        Assert.That(
            factory.GetOrCreate([TestToolset.Web.Wire()], "testprod.lookup", RoleLevel.Lookup,
                tool: "ReadRenderedPage"), Is.Not.SameAs(lookup),
            "the tool is part of the key");
    }

    /// <summary>A lookup agent's tool that its toolsets don't have is refused before anything is built.</summary>
    [Test]
    public void AToolTheToolsetsDontHave_IsRefused_BeforeAnythingIsBuilt()
    {
        var factory = Factory();

        var ex = Assert.Throws<ToolsetException>(() =>
            factory.GetOrCreate([TestToolset.Web.Wire()], "testprod.lookup", RoleLevel.Lookup,
                tool: "ReadWorkspaceFile"))!;

        Assert.That(ex.Message, Does.Contain("ReadWorkspaceFile").And.Contain(TestToolset.Web.Wire()));
        Assert.That(factory.Profiles, Is.Empty);
    }
}
