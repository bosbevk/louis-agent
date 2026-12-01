using LouisAgent.Core.Config;
using LouisAgent.Core.Config.ToolSearch;
using LouisAgent.Core.Tests.Config.Settings;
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
            Assert.That((options.AgentMaxDepth, options.SubSessionPromptBudget),
                Is.EqualTo((AgentOptions.DefaultAgentMaxDepth, AgentOptions.DefaultSubSessionPromptBudget)));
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

    /// <summary>The replay settings are read trimmed, and blank ones are none, so no recordings are kept.</summary>
    [Test]
    public void TheReplaySettings_AreRead_TrimmedAndNoneWhenBlank()
    {
        var set = With(("WebReplay", " record "), ("ReplayDirectory", " /data/replay "));
        var blank = With(("WebReplay", "  "), ("ReplayDirectory", "   "));

        Assert.Multiple(() =>
        {
            Assert.That((set.WebReplay, set.ReplayDirectory, set.KeepsRecordings),
                Is.EqualTo(("record", "/data/replay", true)));
            Assert.That((blank.WebReplay, blank.ReplayDirectory, blank.KeepsRecordings),
                Is.EqualTo(((string?)null, (string?)null, false)));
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
        var peers = With(("AgentPeers:Coder", "http://coder:8080"), ("AgentPeers:writer", "https://w.example/api"))
            .AgentPeers;

        Assert.Multiple(() =>
        {
            Assert.That(peers.Keys, Is.EquivalentTo(new[] { "coder", "writer" }));
            Assert.That(peers["coder"].ToString(), Is.EqualTo("http://coder:8080/"));
            Assert.That(peers["writer"].ToString(), Is.EqualTo("https://w.example/api/"));
        });
    }

    /// <summary>A peer whose address isn't http or https stops the host at start, naming it.</summary>
    [Test]
    public void APeerThatIsntHttp_StopsTheStart_NamingIt() =>
        Assert.That(() => With(("AgentPeers:ftp", "ftp://x")),
            Throws.TypeOf<OptionsValidationException>().With.Message.Contains("ftp"));

    /// <summary>Each peer's own key is read by its peer's name, lower-cased, the key kept whole.</summary>
    [Test]
    public void PeerKeys_AreReadByName() =>
        Assert.That(With(("AgentPeerKeys:Partner", "k1=x"), ("AgentPeerKeys:other", "k2")).AgentPeerKeys,
            Is.EquivalentTo(new Dictionary<string, string>
            {
                ["partner"] = "k1=x",
                ["other"] = "k2"
            }));

    /// <summary>Rates set empty are off; tool search reads its mode by name.</summary>
    [Test]
    public void RatesSetEmpty_AreOff_AndToolSearchReadsItsMode()
    {
        var options = With(("RatesUrl", ""), ("ToolSearch", "off"));

        Assert.That((options.RatesUrl, options.ToolSearch), Is.EqualTo(((string?)null, ToolSearchMode.Off)));
    }

    /// <summary>A time zone this machine doesn't know stops the host at start, naming the setting.</summary>
    [Test]
    public void AnUnknownTimeZone_StopsTheStart_NamingIt() =>
        Assert.That(() => With(("HostTimeZone", "Mars/Olympus_Mons")),
            Throws.TypeOf<OptionsValidationException>().With.Message.Contains("HostTimeZone"));

    /// <summary>A depth or a budget below zero, or text, stops the host at start.</summary>
    [TestCase("AgentMaxDepth", "-1")]
    [TestCase("SubSessionPromptBudget", "-5")]
    [TestCase("AgentMaxDepth", "four")]
    public void ANumberThatCantBeRight_StopsTheStart(string key, string value) =>
        Assert.That(() => With((key, value)), Throws.InstanceOf<Exception>());
}
