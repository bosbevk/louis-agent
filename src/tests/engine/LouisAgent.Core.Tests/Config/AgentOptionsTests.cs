using LouisAgent.Abstractions.Logging.Content;
using LouisAgent.Abstractions.Packs;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Agent.Toolsets;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Config.ToolSearch;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Web;
using LouisAgent.Core.Tests.Config.Settings;
using LouisAgent.Core.Web.Abstractions.Choices;
using Microsoft.Extensions.Options;

namespace LouisAgent.Core.Tests.Config;

/// <summary>
/// Core's settings, bound from the <c>Agent</c> section of a host's configuration: what is given is read, trimmed and
/// lower-cased where a name is, what isn't keeps its default, the workspace root is found when none is given, and a
/// value that can't be right stops the host at start, naming its key.
/// </summary>
public class AgentOptionsTests
{
    /// <summary>Core's settings bound from these keys, as a host's builder binds them.</summary>
    private static AgentOptions With(params (string Key, string? Value)[] settings) => BoundSettings.Agent(settings);

    /// <summary>With nothing given, every setting keeps its default and the workspace root is found.</summary>
    [Test]
    public void NothingGiven_KeepsTheDefaults_AndFindsTheWorkspace()
    {
        var options = With();

        Assert.Multiple(() =>
        {
            Assert.That(options.WorkspaceRoot, Is.Not.Empty);
            Assert.That(options.SkillsDirectory, Is.Null);
            Assert.That(options.UsageLedger, Is.True);
            Assert.That(options.RatesUrl, Is.EqualTo(AgentOptions.DefaultRatesUrl));
            Assert.That(options.ToolSearch, Is.EqualTo(ToolSearchMode.Auto));
            Assert.That(options.AuditStore, Is.EqualTo(AuditStoreKind.File));
        });
    }

    /// <summary>The repository's root is the nearest folder up with a .git or a solution.</summary>
    [Test]
    public void FindRepositoryRoot_WalksUpToDirectoryWithGit()
    {
        var root = Directory.CreateTempSubdirectory("repo-root-").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(root, ".git"));
            var nested = Directory.CreateDirectory(Path.Combine(root, "src", "app")).FullName;

            Assert.That(AgentOptions.FindRepositoryRoot(nested), Is.EqualTo(root));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>A workspace root given is used, as a full path.</summary>
    [Test]
    public void AWorkspaceRootGiven_IsUsed()
    {
        var explicitRoot = Path.GetTempPath();

        Assert.That(With(("WorkspaceRoot", explicitRoot)).WorkspaceRoot, Is.EqualTo(Path.GetFullPath(explicitRoot)));
    }

    /// <summary>The browser's name for itself is read, and a blank one is none: Chrome's own is sent.</summary>
    [Test]
    public void BrowserUserAgent_IsRead_AndABlankOneIsNone()
    {
        const string named = "Puls/1.0 (+https://example.test; reads a page on a user's behalf)";

        Assert.Multiple(() =>
        {
            Assert.That(With(("BrowserUserAgent", named)).BrowserUserAgent, Is.EqualTo(named));
            Assert.That(With(("BrowserUserAgent", "   ")).BrowserUserAgent, Is.Null);
            Assert.That(With().BrowserUserAgent, Is.Null);
        });
    }

    /// <summary>
    /// The replay settings are read trimmed; an empty choice and a blank directory are the defaults: the live web,
    /// and no recordings kept.
    /// </summary>
    [Test]
    public void TheReplaySettings_AreRead_TrimmedAndTheDefaultsWhenEmptyOrBlank()
    {
        var set = With(("WebReplay", " record "), ("ReplayDirectory", " /data/replay "));
        var blank = With(("WebReplay", ""), ("ReplayDirectory", "   "));

        Assert.Multiple(() =>
        {
            Assert.That((set.WebReplay, set.ReplayDirectory, set.KeepsRecordings),
                Is.EqualTo((WebReplayMode.Record, "/data/replay", true)));
            Assert.That((blank.WebReplay, blank.ReplayDirectory, blank.KeepsRecordings),
                Is.EqualTo((WebReplayMode.Off, (string?)null, false)));
        });
    }

    /// <summary>The roles are a list, each lower-cased and once.</summary>
    [Test]
    public void RolesEnabled_AreAList_LowerCasedAndEachOnce() =>
        Assert.That(With(("RolesEnabled:0", SampleRole.Alpha.ToUpperInvariant()), ("RolesEnabled:1", "puls/voice-af"),
                ("RolesEnabled:2", SampleRole.Alpha)).RolesEnabled,
            Is.EqualTo(new[] { SampleRole.Alpha, "puls/voice-af" }));

    /// <summary>Peers are named addresses: names lower-cased, an address given a trailing slash.</summary>
    [Test]
    public void Peers_AreNamedAddresses_LowerCasedWithATrailingSlash()
    {
        var peers = With(("AgentPeers:Coder", "http://coder:8080"), ("AgentPeers:writer", "https://w.example/api"),
            ("DefaultPeerApiKey", "k")).AgentPeers;

        Assert.Multiple(() =>
        {
            Assert.That(peers.Keys, Is.EquivalentTo(new[] { "coder", "writer" }));
            Assert.That(peers["coder"].ToString(), Is.EqualTo("http://coder:8080/"));
            Assert.That(peers["writer"].ToString(), Is.EqualTo("https://w.example/api/"));
        });
    }

    /// <summary>
    /// A peer whose address isn't an http or https one, another scheme or none at all, stops the host at start, naming
    /// its key.
    /// </summary>
    [TestCase("ftp", "ftp://x")]
    [TestCase("coder", "louis-agent-coder")]
    [TestCase("coder", "coder-host:8080")]
    public void APeerThatIsntHttp_StopsTheStart_NamingIt(string peer, string address) =>
        Assert.That(() => With(($"AgentPeers:{peer}", address)),
            Throws.TypeOf<OptionsValidationException>().With.Message.Contains($"AgentPeers:{peer}"));

    /// <summary>
    /// A peer this host has no key for, neither its own nor the default, stops the host at start, naming the peer and
    /// its own key's setting: every louis-agent API asks for a key, so each ask would be refused.
    /// </summary>
    [Test]
    public void APeerWithNoKey_StopsTheStart_NamingThePeerAndItsKey() =>
        Assert.That(() => With(("AgentPeers:self", "http://localhost:8080")),
            Throws.TypeOf<OptionsValidationException>()
                .With.Message.Contains("Agent:AgentPeers:self")
                .And.Message.Contains("Agent:PeerKeys:self"));

    /// <summary>
    /// Each peer is checked by its own name: a key for one leaves another without, and that one is named.
    /// </summary>
    [Test]
    public void APeersKey_CoversOnlyThatPeer() =>
        Assert.That(() => With(("AgentPeers:self", "http://localhost:8080"), ("AgentPeers:partner", "https://p.test"),
                ("PeerKeys:self", "k")),
            Throws.TypeOf<OptionsValidationException>()
                .With.Message.Contains("Agent:PeerKeys:partner")
                .And.Message.Not.Contains("Agent:PeerKeys:self"));

    /// <summary>
    /// A blank key is no key: alone it stops the start, naming the peer's key, and beside the default it gives way,
    /// so the default is what the peer is sent.
    /// </summary>
    [Test]
    public void ABlankPeerKey_IsNone() =>
        Assert.Multiple(() =>
        {
            Assert.That(() => With(("AgentPeers:self", "http://localhost:8080"), ("PeerKeys:self", " ")),
                Throws.TypeOf<OptionsValidationException>().With.Message.Contains("Agent:PeerKeys:self"));
            Assert.That(With(("AgentPeers:self", "http://localhost:8080"), ("PeerKeys:self", ""),
                ("DefaultPeerApiKey", "k")).PeerKeys, Does.Not.ContainKey("self"));
        });

    /// <summary>A peer starts with a key of its own, or with the default one, and no peer needs no key.</summary>
    [Test]
    public void APeerWithAKey_OrNoPeer_Starts() =>
        Assert.Multiple(() =>
        {
            Assert.That(() => With(("AgentPeers:self", "http://localhost:8080"), ("DefaultPeerApiKey", "k")),
                Throws.Nothing);
            Assert.That(() => With(("AgentPeers:Self", "http://localhost:8080"), ("PeerKeys:self", "k")),
                Throws.Nothing);
            Assert.That(() => With(), Throws.Nothing);
        });

    /// <summary>Each peer's own key is read by its peer's name, lower-cased, the key kept whole.</summary>
    [Test]
    public void PeerKeys_AreReadByName() =>
        Assert.That(With(("PeerKeys:Partner", "k1=x"), ("PeerKeys:other", "k2")).PeerKeys,
            Is.EquivalentTo(new Dictionary<string, string>
            {
                ["partner"] = "k1=x",
                ["other"] = "k2"
            }));

    /// <summary>
    /// The key a host sends a peer that has none of its own is its own setting, apart from its servers' keys.
    /// </summary>
    [Test]
    public void TheDefaultPeerKey_IsReadAsItsOwnSetting() =>
        Assert.That(With(("DefaultPeerApiKey", "outbound")).DefaultPeerApiKey, Is.EqualTo("outbound"));

    /// <summary>Rates set empty are off; tool search reads its mode by name.</summary>
    [Test]
    public void RatesSetEmpty_AreOff_AndToolSearchReadsItsMode()
    {
        var options = With(("RatesUrl", ""), ("ToolSearch", "off"));

        Assert.That((options.RatesUrl, options.ToolSearch), Is.EqualTo(((string?)null, ToolSearchMode.Off)));
    }

    /// <summary>
    /// The interpreters every script runs with are read from <c>Agent:Scripts</c>, a blank as none, and the engine
    /// hands a pack those same ones, so a skill and a tool run the same Python.
    /// </summary>
    [Test]
    public void TheInterpreters_AreReadFromScripts_AndHandedToAPack()
    {
        var options = With(("Scripts:PythonPath", "/usr/bin/python3"), ("Scripts:PythonVenv", " "),
            ("Scripts:PowerShellPath", "/usr/bin/pwsh"), ("Scripts:BashPath", "/bin/bash"));
        var limits = new EngineLimits();
        IPackContext context = new ToolsetContext(options, new NoWebAccess(limits.Web), limits);

        Assert.Multiple(() =>
        {
            Assert.That((options.Scripts.PythonPath, options.Scripts.PythonVenv, options.Scripts.PowerShellPath,
                    options.Scripts.BashPath),
                Is.EqualTo(("/usr/bin/python3", (string?)null, "/usr/bin/pwsh", "/bin/bash")));
            Assert.That(context.Scripts, Is.SameAs(options.Scripts));
        });
    }

    /// <summary>Each choice is read by its name, its wire name or an alias, as the enum it is.</summary>
    [Test]
    public void TheChoices_AreReadAsTheirEnums()
    {
        var options = With(("WebSearchProvider", "ddg"), ("PageRenderer", "Tavily"), ("WebReplay", "record"),
            ("LogContent", "full"), ("ConsoleLog", "warnings"), ("RatesFormat", "rates-json"),
            ("AuditStore", "mongo"));

        Assert.That((options.WebSearchProvider, options.PageRenderer, options.WebReplay, options.LogContent,
                options.ConsoleLog, options.RatesFormat, options.AuditStore),
            Is.EqualTo(((WebSearchProviderKind?)WebSearchProviderKind.DuckDuckGo,
                (PageRendererKind?)PageRendererKind.Tavily, WebReplayMode.Record, LogContentMode.Full,
                ConsoleLogMode.Warnings, RatesFormat.RatesJson, AuditStoreKind.Mongo)));
    }

    /// <summary>
    /// A choice given a word it hasn't, a number or only white space, stops the host at start, naming the setting.
    /// </summary>
    [TestCase("WebSearchProvider", "bing")]
    [TestCase("PageRenderer", "firefox")]
    [TestCase("WebSearchProvider", "  ")]
    [TestCase("PageRenderer", "  ")]
    [TestCase("WebReplay", "  ")]
    [TestCase("WebReplay", "1")]
    [TestCase("LogContent", "everything")]
    [TestCase("ConsoleLog", "errors")]
    [TestCase("ConsoleLog", "none")]
    [TestCase("RatesFormat", "xml")]
    [TestCase("AuditStore", "sqlite")]
    [TestCase("AuditStore", "  ")]
    public void AnUnknownChoice_StopsTheStart_NamingIt(string key, string value) =>
        Assert.That(() => With((key, value)), Throws.Exception.With.Message.Contains($"Agent:{key}"));

    /// <summary>A time zone this machine doesn't know stops the host at start, naming the setting.</summary>
    [Test]
    public void AnUnknownTimeZone_StopsTheStart_NamingIt() =>
        Assert.That(() => With(("HostTimeZone", "Mars/Olympus_Mons")),
            Throws.TypeOf<OptionsValidationException>().With.Message.Contains("HostTimeZone"));

    /// <summary>
    /// A run-as user this machine has no such user for stops the host at start, naming the setting: on Windows,
    /// where a process can't change its user without a password, any one does.
    /// </summary>
    [Test]
    public void ARunAsUserTheMachineLacks_StopsTheStart_NamingIt() =>
        Assert.That(() => With(("Scripts:RunAs", "no-such-user-here")),
            Throws.TypeOf<OptionsValidationException>().With.Message.Contains("Agent:Scripts:RunAs"));

    /// <summary>No run-as user is the host's own, and starts.</summary>
    [Test]
    public void NoRunAsUser_Starts() =>
        Assert.That(With(("Scripts:RunAs", "")).Scripts.RunAs, Is.Null);

    /// <summary>
    /// A skills' owner that isn't an http or https address stops the host at start, naming the setting.
    /// </summary>
    [TestCase("api:8080")]
    [TestCase("ftp://api/")]
    public void ASkillAuthorityThatIsntAnAddress_StopsTheStart_NamingIt(string authority) =>
        Assert.That(() => With(("SkillAuthority", authority)),
            Throws.TypeOf<OptionsValidationException>().With.Message.Contains("Agent:SkillAuthority"));

    /// <summary>An http address is the skills' owner, and an empty one is none: this host owns its skills.</summary>
    [Test]
    public void ASkillAuthority_IsItsAddress_AndEmptyIsNone() =>
        Assert.Multiple(() =>
        {
            Assert.That(With(("SkillAuthority", "http://api:8080/")).SkillAuthority, Is.EqualTo("http://api:8080/"));
            Assert.That(With(("SkillAuthority", "")).SkillAuthority, Is.Null);
        });

    /// <summary>A skills seed whose folder isn't there stops the host at start, naming the setting.</summary>
    [Test]
    public void ASkillsSeedThatIsntThere_StopsTheStart_NamingIt() =>
        Assert.That(() => With(("SkillsSeedDirectory", Path.Combine(Path.GetTempPath(), "no-such-seed-here"))),
            Throws.TypeOf<OptionsValidationException>().With.Message.Contains("Agent:SkillsSeedDirectory"));

    /// <summary>
    /// A skills seed whose folder holds no whole-number version in its .seed stops the host at start, naming the
    /// setting, rather than failing every skill once a new skills folder first opens.
    /// </summary>
    [TestCase(null)]
    [TestCase("abc")]
    public void ASkillsSeedWithoutItsVersion_StopsTheStart_NamingIt(string? version)
    {
        string seed = Directory.CreateTempSubdirectory("unversioned-seed-").FullName;
        if (version is not null) File.WriteAllText(Path.Combine(seed, ".seed"), version);

        try
        {
            Assert.That(() => With(("SkillsSeedDirectory", seed)),
                Throws.TypeOf<OptionsValidationException>().With.Message.Contains("has no .seed holding its version"));
        }
        finally
        {
            Directory.Delete(seed, recursive: true);
        }
    }
}
