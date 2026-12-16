using LouisAgent.Api.Sessions.Owners;
using LouisAgent.Core.Web;
using LouisAgent.Api.Config.Limits;
using LouisAgent.Api.Sessions.Opening;
using LouisAgent.Api.Sessions.Store;
using LouisAgent.Api.Testing;
using LouisAgent.Choices;
using LouisAgent.Api.Contracts.Info;
using LouisAgent.SessionStream.Wire.Replies;
using LouisAgent.Api.Endpoints.Info;
using LouisAgent.Api.Sessions;
using LouisAgent.Api.Sessions.Requests;
using LouisAgent.Core.Hosting.SessionLlms;
using LouisAgent.Core.Usage.Records;
using LouisAgent.Core.Agent.Toolsets;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Config.Models;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Engines;
using LouisAgent.Core.Sessions.Replay;
using LouisAgent.Core.Delegation;
using LouisAgent.Core.Prompting.Roles;
using LouisAgent.SessionStream.Wire.Requests;

namespace LouisAgent.Api.Tests.Sessions;

/// <summary>
/// A session picks its toolsets when it opens and keeps them, and sessions with different lists don't share tools.
/// No model, network or web host: the sessions run on a factory whose client is never called.
/// </summary>
public class AgentSessionsTests
{
    /// <summary>
    /// The repo's root folder, so the sessions find the real skills.
    /// </summary>
    private static string RepoRoot { get; } = TestPaths.RepoRoot;

    /// <summary>
    /// What the sessions run with: the test agent and its packs (the web and the calculator), the tests' own
    /// tools, and a pack whose toolset is known but off on this instance, as a pack that misses its setting is.
    /// </summary>
    private static AgentCatalog TestCatalog() =>
        new([TestAgent.Identity],
        [
            .. TestAgent.Packs, TestTools.Pack,
            new FakePack(OffPack,
            [
                FakePack.Toolset(OffPack, typeof(FakeShopTools), _ => [new FakeShopTools()]) with
                {
                    MissingSettings = _ => ["OFF_PACK_URL"]
                }
            ])
        ]);

    /// <summary>The pack this instance knows but hasn't set up.</summary>
    internal const string OffPack = "offpack";

    /// <summary>
    /// Fresh sessions on the test agent's catalogue, with a model that's never called; a test of the depth setting
    /// gives its own deepest level, a test of the API's limits its own, today's otherwise, a test of a restored
    /// chat its own store, and a test of the model a chat runs on the host's profiles.
    /// </summary>
    internal static AgentSessions Sessions(IReadOnlyList<SessionLlm>? llms = null, int? maxDepth = null,
        ApiLimits? apiLimits = null, ISessionStore? store = null, LlmSettings? models = null)
    {
        var limits = new EngineLimits();
        if (maxDepth is { } deepest) limits.Delegation.MaxDepth = deepest;
        return new AgentSessions(Engines(TestOptions(), llms, limits, models), apiLimits ?? new ApiLimits(), store);
    }

    /// <summary>
    /// An engine factory on a model that's never called, over these settings and limits and the test catalogue, with
    /// the profiles given as models a chat may name.
    /// </summary>
    private static AgentEngineFactory Engines(AgentOptions options, IReadOnlyList<SessionLlm>? llms = null,
        EngineLimits? limits = null, LlmSettings? models = null)
    {
        var defaults = new AgentEngineParts(limits ?? new EngineLimits());
        models ??= new LlmSettings();
        var parts = new AgentEngineFactoryParts(new NoModel(), options, defaults)
        {
            Services = new HostServices(WebAccess.Create),
            SessionLlms = llms ?? TestModels.SessionLlmsOf(models, new NoModel()),
            Pairs = models.Pairs(),
            Catalog = TestCatalog()
        };
        return new AgentEngineFactory(parts);
    }

    /// <summary>A skills folder of the tests' own, so no session reads or writes a demo's.</summary>
    private static string SkillsFolder { get; } = Directory.CreateTempSubdirectory("agent-sessions-skills-").FullName;

    /// <summary>
    /// The settings the sessions run with: the repo as the workspace, a peer for the lookup agents (this instance
    /// itself) and a lookup agent on the instance's own model.
    /// </summary>
    private static AgentOptions TestOptions() => new()
    {
        WorkspaceRoot = RepoRoot,
        SkillsDirectory = SkillsFolder,
        RatesUrl = null,
        AgentPeers = new Dictionary<string, Uri> { [TestAgent.Name] = new("http://testagent:8080/") },
        LookupLlms = new Dictionary<string, IReadOnlyList<string>> { [TestAgent.OtherLookup] = [LookupAsk.InstanceLlm] }
    };

    /// <summary>
    /// The names of the tools a session's model can call.
    /// </summary>
    private static string[] Names(AgentSession session) => session.Engine.Tools.Select(t => t.Name).ToArray();

    /// <summary>
    /// A session that asks for files gets the file tools and none of git's.
    /// </summary>
    [Test]
    public async Task ASessionWithFiles_HasNoGitTools()
    {
        var session = (await Sessions().CreateAsync(new SessionRequest([TestToolset.Files.Wire()])));

        Assert.That(session.Toolsets, Is.EqualTo(new[] { TestToolset.Files.Wire() }));
        Assert.That(Names(session), Does.Contain("ReadWorkspaceFile").And.Not.Contain("GetStatus"));
    }

    /// <summary>
    /// Naming no toolsets gives you the default, which is just the skills.
    /// </summary>
    [Test]
    public async Task NoToolsets_GivesTheDefault_SkillsOnly()
    {
        var session = (await Sessions().CreateAsync(new SessionRequest()));

        Assert.That(session.Toolsets, Is.EqualTo(AgentSessions.DefaultToolsets));
        Assert.That(Names(session), Does.Contain("CreateSkill").And.Not.Contain("ReadWorkspaceFile"));
    }

    /// <summary>
    /// An empty list really means none: only the tool every session has, the clock.
    /// </summary>
    [Test]
    public async Task AnEmptyList_GivesNoToolsets()
    {
        Assert.That(Names((await Sessions().CreateAsync(new SessionRequest([])))),
            Is.EquivalentTo(new[] { "GetToday" }));
    }

    /// <summary>
    /// Sessions with different toolsets get different engines; two with the same list share one engine but each keeps
    /// its own history.
    /// </summary>
    [Test]
    public async Task TwoSessionsWithDifferentLists_DontShareTools_TwoWithTheSameShareAnEngine()
    {
        var sessions = Sessions();

        var files = (await sessions.CreateAsync(new SessionRequest([TestToolset.Files.Wire()])));
        var git = (await sessions.CreateAsync(new SessionRequest([TestToolset.Git.Wire()])));
        var filesAgain = (await sessions.CreateAsync(new SessionRequest(["FILES"])));

        Assert.That(git.Engine, Is.Not.SameAs(files.Engine));
        Assert.That(Names(git), Does.Not.Contain("ReadWorkspaceFile"));
        Assert.That(filesAgain.Engine, Is.SameAs(files.Engine), "one engine, one cacheable prefix per profile");
        Assert.That(filesAgain.Conversation, Is.Not.SameAs(files.Conversation), "but each session its own history");
    }

    /// <summary>
    /// A toolset we don't know is refused, and the refusal lists the ones we do.
    /// </summary>
    [Test]
    public void AnUnknownToolset_IsRefused_WithTheValidNames()
    {
        Assert.That(async () => (await Sessions().CreateAsync(new SessionRequest([TestToolset.Files.Wire(), "nope"]))),
            Throws.TypeOf<ToolsetException>().With.Message.Contain("Valid names").And.Message
                .Contain(TestToolset.Files.Wire()));
    }

    /// <summary>
    /// An optional toolset this instance doesn't have is quietly left out, and the session lists only what it loaded.
    /// </summary>
    [Test]
    public async Task AnOptionalToolset_ThisInstanceLacks_IsLeftOut_AndTheSessionSaysWhatItLoaded()
    {
        // A parent may hand an optional toolset; here its pack misses its setting, so the session gets
        // the web alone.
        var session =
            (await Sessions().CreateAsync(new SessionRequest([TestToolset.Web.Wire(), $"{OffPack}?"], Depth: 1)));

        Assert.That(session.Toolsets, Is.EqualTo(new[] { TestToolset.Web.Wire() }));
        Assert.That(Names(session), Does.Contain("FetchUrl").And.Not.Contain("FindFakeProducts"));
    }

    /// <summary>
    /// A subagent brings its own toolsets: its parent hands it the files, and its role's header adds the web and the
    /// calculator.
    /// </summary>
    [Test]
    public async Task ASubagent_LoadsTheToolsetsItsRoleNames()
    {
        // A role's header names its toolsets, so they come with the role, beside what the parent
        // passed.
        var subagent = await Sessions()
            .CreateAsync(new SessionRequest([TestToolset.Files.Wire()], Depth: 1, Role: TestAgent.Researcher));

        Assert.That(subagent.Toolsets,
            Is.EquivalentTo(new[] { TestToolset.Files.Wire(), TestToolset.Web.Wire(), TestToolset.Calculator.Wire() }));
        Assert.That(Names(subagent),
            Does.Contain("ReadWorkspaceFile").And.Contain("FetchUrl").And.Contain("Calculate"));
    }

    /// <summary>
    /// You can look a session up by its id until it's removed.
    /// </summary>
    [Test]
    public async Task ASession_IsFoundById_UntilRemoved()
    {
        var sessions = Sessions();
        var session = (await sessions.CreateAsync(new SessionRequest([TestToolset.Files.Wire()])));

        Assert.That(sessions.Get(session.Id), Is.SameAs(session));
        Assert.That((await sessions.RemoveAsync(session.Id, SessionCaller.Operator)), Is.True);
        Assert.That(sessions.Get(session.Id), Is.Null);
    }

    /// <summary>
    /// Only a top-level session gets the routing instructions; a sub-session keeps just its toolsets' guides.
    /// </summary>
    [Test]
    public async Task ASubSession_HasNoRouter_ATopLevelOneHas()
    {
        // default.md picks toolsets and delegates; a sub-session's toolsets were chosen for it and it can't
        // delegate.
        var sessions = Sessions();

        var top = (await sessions.CreateAsync(new SessionRequest([TestToolset.Files.Wire()])));
        var sub = (await sessions.CreateAsync(new SessionRequest([TestToolset.Files.Wire()], Depth: 1)));

        Assert.That(top.Engine.SkillDocumentation, Does.Contain(TestAgent.RoutingHeading));
        Assert.That(sub.Engine.SkillDocumentation, Does.Not.Contain(TestAgent.RoutingHeading));
        Assert.That(sub.Engine.SkillDocumentation, Does.Contain("# Files Skills"), "its toolsets' guides stay");
    }

    /// <summary>
    /// A role we don't know is refused.
    /// </summary>
    [Test]
    public void AnUnknownRole_IsRefused()
    {
        Assert.ThrowsAsync<RoleException>(async () =>
            await Sessions().CreateAsync(new SessionRequest([TestToolset.Files.Wire()], Role: "nobody-here")));
    }

    /// <summary>
    /// A role opens at its own level: a subagent below the top, never at it; the voice at the top, and also
    /// lower down, still as a voice, when another agent asks it.
    /// </summary>
    [Test]
    public async Task ARole_OpensOnlyAtItsOwnLevel()
    {
        // At the top only a voice; below it, the role's own folder: the depth decides only how deep it may go.
        var sessions = Sessions();

        Assert.ThrowsAsync<RoleException>(async () =>
            await sessions.CreateAsync(new SessionRequest([TestToolset.Web.Wire()], Role: TestAgent.Researcher)));
        Assert.That(
            (await sessions.CreateAsync(new SessionRequest([TestToolset.Web.Wire()], Depth: 1, Role: TestAgent.Voice)))
            .Role,
            Is.EqualTo(TestAgent.Voice));
        Assert.That(
            (await sessions.CreateAsync(new SessionRequest([TestToolset.Web.Wire()], Role: TestAgent.Voice))).Role,
            Is.EqualTo(TestAgent.Voice));
        Assert.That(
            (await sessions.CreateAsync(new SessionRequest([TestToolset.Web.Wire()], Depth: 1,
                Role: TestAgent.Researcher))).Role,
            Is.EqualTo(TestAgent.Researcher));
    }

    /// <summary>
    /// A session that names no role gets the default voice.
    /// </summary>
    [Test]
    public async Task NoRole_IsTheDefault()
    {
        var session = (await Sessions().CreateAsync(new SessionRequest([TestToolset.Files.Wire()], Role: "")));

        Assert.That(session.Role, Is.Null);
        Assert.That(session.Engine.SkillDocumentation, Does.Contain(TestAgent.VoiceHeading));
    }

    /// <summary>
    /// The user's place carries their location only when they shared it, and their time zone whenever it's sent.
    /// </summary>
    [Test]
    public async Task ThePlace_HasTheLocationWhenShared_AndTheTimeZoneAlways()
    {
        // A time zone sent without a location is kept (GetToday in the user's time).
        Assert.That(
            new CreateSessionRequest(null, null, null, Location: " Pretoria ", TimeZone: "Africa/Johannesburg").Place(),
            Is.EqualTo(new LouisAgent.Core.Sessions.UserPlace("Pretoria", "Africa/Johannesburg")));
        Assert.That(new CreateSessionRequest(null, null, null, TimeZone: "Europe/London").Place(),
            Is.EqualTo(new LouisAgent.Core.Sessions.UserPlace(null, "Europe/London")));
        Assert.That(new CreateSessionRequest(null, null, null).Place(), Is.Null);

        var session = (await Sessions().CreateAsync(new SessionRequest([TestToolset.Files.Wire()],
            Place: new LouisAgent.Core.Sessions.UserPlace("Pretoria", null))));
        Assert.That(session.Place!.Location, Is.EqualTo("Pretoria"));
    }

    /// <summary>
    /// A session keeps the replay it was opened with for all its turns, and one opened without has none.
    /// </summary>
    [Test]
    public async Task ASessionKeepsTheReplayItWasOpenedWith()
    {
        // Resolved once when the session opens (ReplayResolution), then kept for its turns.
        var replay =
            new SessionReplay(WebReplayMode.Record,
                "run_1:cook:1/bobotie", false);

        Assert.That(
            (await Sessions().CreateAsync(new SessionRequest([TestToolset.Files.Wire()], Replay: replay))).Replay,
            Is.EqualTo(replay));
        Assert.That((await Sessions().CreateAsync(new SessionRequest([TestToolset.Files.Wire()]))).Replay, Is.Null);
    }

    /// <summary>
    /// Writes a view as the JSON the API would send, so a test can check the words callers see.
    /// </summary>
    private static string Json(object view) => System.Text.Json.JsonSerializer.Serialize(view, SessionJson.SnakeCase);

    /// <summary>
    /// What the API sends for a session says "role", never the old "personality".
    /// </summary>
    [Test]
    public async Task TheSessionJson_SaysRole_NotPersonality()
    {
        var cook = await Sessions()
            .CreateAsync(new SessionRequest([TestToolset.Web.Wire()], Depth: 1, Role: TestAgent.Researcher));

        Assert.That(Json(SessionCreatedReply.Of(cook)),
            Does.Contain($"\"role\":\"{TestAgent.Researcher}\"").And.Not.Contain("personality"));
        Assert.That(Json(SessionReply.Of(cook)),
            Does.Contain($"\"role\":\"{TestAgent.Researcher}\"").And.Not.Contain("personality"));
    }

    /// <summary>
    /// A subagent the chat keeps open shows up in the session's JSON with its role.
    /// </summary>
    [Test]
    public async Task ASubSessionTheChatKeeps_IsListedWithItsRole()
    {
        var session = (await Sessions().CreateAsync(new SessionRequest([TestToolset.Files.Wire()])));
        await session.SubSessions.AddAsync(Kept("sess_cook", []));

        Assert.That(Json(SessionReply.Of(session)),
            Does.Contain($"\"role\":\"{TestAgent.Researcher}\"").And.Not.Contain("personality"));
    }

    /// <summary>
    /// The roles list names the default and groups the roles by level.
    /// </summary>
    [Test]
    public void TheRolesBody_HasTheDefaultAndTheRolesPerLevel()
    {
        // The roles body, served at GET /v1/roles (ADR 0039).
        var engines = Engines(TestOptions());

        string roles = System.Text.Json.JsonSerializer.Serialize(RolesReply.Of(engines), InfoJson.SnakeCase);

        Assert.That(roles,
            Does.Contain($"\"default\":\"{TestAgent.Voice}\"").And.Contain("\"subagents\":[").And
                .Contain(TestAgent.Researcher));
    }

    /// <summary>
    /// A subagent sub-session the chat keeps open; closing it writes its id into the list you pass, so a test can
    /// see it was closed.
    /// </summary>
    private static LouisAgent.Core.Sessions.SubSessions.OpenSubSession Kept(string sessionId, List<string> closed) =>
        new(new Uri("http://testagent/"), sessionId, TestAgent.Name, [TestToolset.Web.Wire()], TestAgent.Researcher,
            () =>
            {
                closed.Add(sessionId);
                return Task.CompletedTask;
            });

    /// <summary>
    /// Deleting a chat closes the subagents it kept open on the peer too.
    /// </summary>
    [Test]
    public async Task RemovingASession_ClosesTheSubSessionsItKept()
    {
        // The chat is deleted, so its subagents are deleted on the peer too.
        var sessions = Sessions();
        var session =
            (await sessions.CreateAsync(new SessionRequest([
                TestToolset.Files.Wire()
            ]))); // the test factory has no peers; the registry doesn't care
        var closed = new List<string>();
        await session.SubSessions.AddAsync(Kept("sess_cook", closed));

        Assert.That((await sessions.RemoveAsync(session.Id, SessionCaller.Operator)), Is.True);

        Assert.That(closed, Is.EqualTo(new[] { "sess_cook" }));
        Assert.That(session.SubSessions.Open, Is.Empty);
    }

    /// <summary>
    /// A session left idle longer than the host's limit is dropped, and its subagents are closed with it.
    /// </summary>
    [Test]
    public async Task AnIdleSession_IsDropped_WithItsSubSessions()
    {
        var sessions = Sessions(apiLimits: new ApiLimits { IdleChat = TimeSpan.FromMinutes(1) });
        var session = (await sessions.CreateAsync(new SessionRequest([TestToolset.Files.Wire()])));
        var closed = new List<string>();
        await session.SubSessions.AddAsync(Kept("sess_cook", closed));

        int dropped = sessions.DropIdle(DateTimeOffset.UtcNow + TimeSpan.FromMinutes(2));

        Assert.That(dropped, Is.EqualTo(1));
        Assert.That(sessions.Get(session.Id), Is.Null);
        Assert.That(closed, Is.EqualTo(new[] { "sess_cook" }));
    }

    /// <summary>
    /// A sub-session gets a role only when its parent names one; without, it has just the default voice.
    /// </summary>
    [Test]
    public async Task ASubSessionWithoutARole_GetsNone_AndAGivenOneIsKept()
    {
        // A role is named by the parent, never derived from the toolsets; with none, the default mode's voice
        // only.
        var sessions = Sessions();

        var unnamed = (await sessions.CreateAsync(new SessionRequest([TestToolset.Web.Wire()], Depth: 1)));
        Assert.That(unnamed.Role, Is.Null);
        Assert.That(unnamed.Engine.SkillDocumentation,
            Does.Contain(TestAgent.VoiceHeading).And.Not.Contain(TestAgent.RoutingHeading));
        Assert.That(
            (await sessions.CreateAsync(new SessionRequest([TestToolset.Web.Wire()], Depth: 1,
                Role: TestAgent.Researcher))).Role,
            Is.EqualTo(TestAgent.Researcher));
        Assert.That((await sessions.CreateAsync(new SessionRequest([TestToolset.Web.Wire()]))).Role, Is.Null,
            "a top-level session that names none gets the default voice");
    }

    /// <summary>
    /// A session can run on another model by naming its pair, and gets its own engine for it; one that names none
    /// runs on the host's own pair.
    /// </summary>
    [Test]
    public async Task ASessionNamingAPair_KeepsIt_AndOneWithout_HasTheHostsOwn()
    {
        var sessions = Sessions(models: TestModels.HaikuAndQwen());

        var local = await sessions.CreateAsync(new SessionRequest([TestToolset.Web.Wire()], Depth: 1,
            Pair: new ModelPair("qwen", ThinkingEffort.Off)));
        var own = await sessions.CreateAsync(new SessionRequest([TestToolset.Web.Wire()], Depth: 1));

        Assert.That(local.Pair, Is.EqualTo(new ModelPair("qwen", ThinkingEffort.Off)));
        Assert.That(own.Pair, Is.EqualTo(new ModelPair("haiku", ThinkingEffort.Low)));
        Assert.That(local.Engine, Is.Not.SameAs(own.Engine), "one engine per model");
    }

    /// <summary>
    /// A pair we don't have is refused, and the refusal names the ones we do.
    /// </summary>
    [Test]
    public void AnUnknownPair_IsRefused_NamingTheOnesThereAre()
    {
        var sessions = Sessions(models: TestModels.HaikuAndQwen());

        var ex = Assert.ThrowsAsync<SessionLlmException>(async () => await sessions.CreateAsync(
            new SessionRequest([TestToolset.Web.Wire()], Pair: new ModelPair("gpt", ThinkingEffort.Low))));
        Assert.That(ex!.Message, Does.Contain("gpt at low").And.Contain("haiku at low (default), qwen at off"));
    }

    /// <summary>
    /// The usage tags a sub-session carries to say which session sent it.
    /// </summary>
    internal static UsageTags ParentOf(AgentSession parent) => new(null, null, null, $"{parent.Id}#1");

    /// <summary>
    /// A lookup agent opens under its subagent with just one of that subagent's tools and its own guide.
    /// </summary>
    [Test]
    public async Task ALookupAgent_OpensAtDepthTwo_WithOneToolItsParentHas()
    {
        // A subagent hands a lookup agent one task and one of its own tools; the peer checks the tool
        // against the parent session it finds here (lookup agents run on the subagent's own instance).
        var sessions = Sessions();
        var cook = (await sessions.CreateAsync(new SessionRequest([TestToolset.Web.Wire()], Depth: 1,
            Role: TestAgent.Researcher)));

        var lookup = (await sessions.CreateAsync(new SessionRequest([TestToolset.Web.Wire()], ParentOf(cook), Depth: 2,
            Role: TestAgent.Lookup, Tool: "FetchUrl")));

        Assert.That(lookup.Depth, Is.EqualTo(2));
        Assert.That(lookup.Tool, Is.EqualTo("FetchUrl"));
        Assert.That(Names(lookup), Is.EqualTo(new[] { "FetchUrl" }));
        Assert.That(lookup.Engine.SkillDocumentation,
            Does.Contain(TestAgent.LookupHeading).And.Not.Contain("# Web Skills"));
        Assert.That(cook.Tool, Is.Null, "a subagent has toolsets, not one tool");
    }

    /// <summary>
    /// A lookup agent can never do more than the subagent that sent it: only the parent's own tools, and never one that
    /// delegates or extends the agent.
    /// </summary>
    [Test]
    public async Task ALookupAgent_GetsOnlyAToolItsParentHas_AndOneThatIsEverHandedDown()
    {
        // Capability delegation: a lookup agent can never do more than the subagent that sent it. The parent's toolbox
        // is the only list, the subagent giving the lookup agent its tools; delegation and self-extension never go
        // down.
        var sessions = Sessions();
        // The reader, which declares no toolsets of its own: the cook's header brings the web.
        var withFiles =
            (await sessions.CreateAsync(
                new SessionRequest([TestToolset.Files.Wire()], Depth: 1, Role: TestAgent.Reader)));
        var withWeb = (await sessions.CreateAsync(new SessionRequest([TestToolset.Web.Wire(), TestToolset.Files.Wire()],
            Depth: 1,
            Role: TestAgent.Researcher)));

        Assert.That(
            async () => (await sessions.CreateAsync(new SessionRequest([TestToolset.Web.Wire()], ParentOf(withFiles),
                Depth: 2,
                Role: TestAgent.Lookup, Tool: "FetchUrl"))),
            Throws.TypeOf<ToolsetException>().With.Message.Contain("parent session has no 'FetchUrl'"));
        Assert.That(
            (await sessions.CreateAsync(new SessionRequest([TestToolset.Files.Wire()], ParentOf(withWeb), Depth: 2,
                Role: TestAgent.Lookup, Tool: "ReadWorkspaceFile"))).Tool,
            Is.EqualTo("ReadWorkspaceFile"), "any tool of the parent's own: which one is the subagent's call");
        Assert.That(
            async () => (await sessions.CreateAsync(new SessionRequest([CoreToolset.Skills.Wire()], ParentOf(withWeb),
                Depth: 2,
                Role: TestAgent.Lookup, Tool: "ReloadSkills"))),
            Throws.TypeOf<ToolsetException>().With.Message.Contain("never handed"));
    }

    /// <summary>
    /// A lookup agent needs a parent we can find, a lookup agent's role and its one tool (that it asks no one is
    /// <c>AskDepthTests</c>').
    /// </summary>
    [Test]
    public async Task ALookupAgent_NeedsAParentItCanFind_ALookupAgentRole_AndATool()
    {
        var sessions = Sessions();
        var cook = (await sessions.CreateAsync(new SessionRequest([TestToolset.Web.Wire()], Depth: 1,
            Role: TestAgent.Researcher)));
        var parent = ParentOf(cook);

        Assert.That(
            async () => (await sessions.CreateAsync(new SessionRequest([TestToolset.Web.Wire()], Depth: 2,
                Role: TestAgent.Lookup,
                Tool: "FetchUrl"))),
            Throws.TypeOf<ToolsetException>().With.Message.Contain("parent"), "no parent");
        Assert.That(
            async () => (await sessions.CreateAsync(new SessionRequest([TestToolset.Web.Wire()],
                new UsageTags(null, null, null, "sess_gone#1"), Depth: 2,
                Role: TestAgent.Lookup, Tool: "FetchUrl"))),
            Throws.TypeOf<ToolsetException>().With.Message.Contain("sess_gone"), "a parent it can't find");
        Assert.That(
            async () => (await sessions.CreateAsync(new SessionRequest([TestToolset.Web.Wire()], parent, Depth: 2,
                Role: TestAgent.Researcher,
                Tool: "FetchUrl"))),
            Throws.TypeOf<ToolsetException>().With.Message.Contain("'tool'"),
            "a subagent's role is no lookup agent role, at any depth");
        Assert.That(
            async () => (await sessions.CreateAsync(new SessionRequest([TestToolset.Web.Wire()], parent, Depth: 2,
                Role: TestAgent.LookupBase,
                Tool: "FetchUrl"))),
            Throws.TypeOf<RoleException>(), "the base is no role");
        Assert.That(
            async () => (await sessions.CreateAsync(new SessionRequest([TestToolset.Web.Wire()], parent, Depth: 2,
                Tool: "FetchUrl"))),
            Throws.TypeOf<RoleException>(), "a lookup agent always has a role");
        Assert.That(
            async () => (await sessions.CreateAsync(new SessionRequest([TestToolset.Web.Wire()], parent, Depth: 2,
                Role: TestAgent.Lookup))),
            Throws.TypeOf<ToolsetException>().With.Message.Contain("'tool'"), "a lookup agent always has its one tool");
        Assert.That(
            async () => (await sessions.CreateAsync(new SessionRequest([TestToolset.Web.Wire()], Depth: 1,
                Role: TestAgent.Researcher,
                Tool: "FetchUrl"))),
            Throws.TypeOf<ToolsetException>().With.Message.Contain("'tool'"),
            "a subagent loads toolsets, not a tool");
    }

    /// <summary>
    /// A lookup agent works out its toolset from the tool it's handed.
    /// </summary>
    [Test]
    public async Task ALookupAgentSession_DerivesItsToolsetFromItsTool()
    {
        // AskAgent sends a lookup agent no toolsets, only the tool; the peer finds the toolset that builds it. There is
        // no lookup agents toolset, since AskAgent asks lookup agents too.
        var sessions = Sessions();
        var cook = (await sessions.CreateAsync(new SessionRequest([TestToolset.Web.Wire()], Depth: 1,
            Role: TestAgent.Researcher)));

        var lookup = (await sessions.CreateAsync(new SessionRequest(null, ParentOf(cook), Depth: 2,
            Role: TestAgent.Lookup,
            Tool: "FetchUrl")));
        Assert.That(lookup.Toolsets, Is.EqualTo(new[] { TestToolset.Web.Wire() }));
        Assert.That(Names(lookup), Is.EqualTo(new[] { "FetchUrl" }));
    }
}
