using LouisAgent.Testing.Secrets;

namespace LouisAgent.Site.IntegrationTests.Docker;

/// <summary>
/// The sites' settings script writes both sites' secrets files into the folder the sites' config/.env names, and
/// only when that folder is absolute and outside this repository and any git work tree. It reads both stores before
/// it replaces either file, and it needs nothing of the demos: the clone it runs in holds none.
/// </summary>
[Category("Integration")]
public class SiteSettingsScriptTests
{
    private const string Script = "src/site/docker/settings.ps1";

    private const string Module = "src/tools/StackSecrets";

    /// <summary>The .env compose reads, which names the folder.</summary>
    private const string EnvFile = "src/site/config/.env";

    private const string SiteStore = "louis-agent-site";

    private const string FrameworkStore = "louis-agent-framework";

    /// <summary>This test's clone, made fresh and removed after.</summary>
    private StackClone _clone = null!;

    /// <summary>A fresh clone for each test, with a secret in each site's store.</summary>
    [SetUp]
    public void SetUp()
    {
        _clone = StackClone.Create(Script, Module);
        _clone.WriteStore(SiteStore,
            """{ "Api:ApiKey": "site-key", "Agent:PeerKeys:self": "stale-key", "Deploy:Only": "release" }""");
        _clone.WriteStore(FrameworkStore, """{ "Api:ApiKey": "framework-key" }""");
    }

    /// <summary>Removes the clone.</summary>
    [TearDown]
    public void TearDown() => _clone.Dispose();

    /// <summary>
    /// A folder outside gets each site's file from its own store, the release's keys left out, and nothing lands in
    /// the clone. The site asks itself as its peer self, so that peer alone is sent its API's key, once, whatever
    /// copy the store keeps for a run from Rider; the framework's site asks no peer.
    /// </summary>
    [Test]
    public void AFolderOutsideEveryRepository_GetsBothFiles_AndTheCloneNone()
    {
        string folder = Path.Combine(_clone.Elsewhere, "site-secrets");
        _clone.WriteLines(EnvFile, $"SITE_SECRETS_FOLDER={folder}");

        var run = _clone.RunScript(Script);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(File.ReadAllText(Path.Combine(folder, "secrets.site.env")),
                Is.EqualTo("Api__ApiKey=site-key\nAgent__PeerKeys__self=site-key\n"));
            Assert.That(File.ReadAllText(Path.Combine(folder, "secrets.framework.env")),
                Is.EqualTo("Api__ApiKey=framework-key\n"));
            Assert.That(_clone.InClone("src/site/secrets"), Does.Not.Exist);
            Assert.That(_clone.InClone("demos"), Does.Not.Exist, "the sites read nothing of the demos");
        });
    }

    /// <summary>
    /// Each site's file gives its sonnet profile the key the store holds for its anthropic profile, so the sonnet
    /// profile runs on the key the site has for Anthropic.
    /// </summary>
    [Test]
    public void EachSitesFile_GivesTheSonnetProfileTheAnthropicKey()
    {
        string folder = Path.Combine(_clone.Elsewhere, "site-secrets");
        _clone.WriteStore(SiteStore, """{ "Api:ApiKey": "site-key", "Llm:Profiles:anthropic:ApiKey": "model-key" }""");
        _clone.WriteStore(FrameworkStore,
            """{ "Api:ApiKey": "framework-key", "Llm:Profiles:anthropic:ApiKey": "model-key" }""");
        _clone.WriteLines(EnvFile, $"SITE_SECRETS_FOLDER={folder}");

        var run = _clone.RunScript(Script);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(File.ReadAllText(Path.Combine(folder, "secrets.site.env")),
                Does.Contain("Llm__Profiles__sonnet__ApiKey=model-key\n"));
            Assert.That(File.ReadAllText(Path.Combine(folder, "secrets.framework.env")),
                Does.Contain("Llm__Profiles__sonnet__ApiKey=model-key\n"));
        });
    }

    /// <summary>
    /// A store that keeps a sonnet key of its own still gives each file one sonnet key, the anthropic profile's, so
    /// the sonnet profile never runs on a stale copy.
    /// </summary>
    [Test]
    public void AStoresOwnSonnetKey_StaysOut_AndEachFileNamesTheAnthropicKeyOnce()
    {
        string folder = Path.Combine(_clone.Elsewhere, "site-secrets");
        const string Keys = """
                            { "Api:ApiKey": "a-key", "Llm:Profiles:anthropic:ApiKey": "model-key",
                              "Llm:Profiles:sonnet:ApiKey": "stale-key" }
                            """;
        _clone.WriteStore(SiteStore, Keys);
        _clone.WriteStore(FrameworkStore, Keys);
        _clone.WriteLines(EnvFile, $"SITE_SECRETS_FOLDER={folder}");

        var run = _clone.RunScript(Script);

        Assert.That(run.ExitCode, Is.Zero, run.Error);
        Assert.That(new[] { "secrets.site.env", "secrets.framework.env" }.Select(file =>
                SonnetLines(File.ReadAllText(Path.Combine(folder, file)))),
            Is.All.EqualTo(new[] { "Llm__Profiles__sonnet__ApiKey=model-key" }));
    }

    /// <summary>
    /// A folder that isn't absolute, or sits in the clone or in another repository, or none at all, stops the
    /// script, naming the setting, and nothing is written.
    /// </summary>
    [TestCase("relative")]
    [TestCase("in the clone")]
    [TestCase("in another repository")]
    [TestCase("missing")]
    public void AFolderThatIsntSafe_StopsTheScript_AndNothingIsWritten(string where)
    {
        string? folder = FolderFor(where);
        _clone.WriteLines(EnvFile, folder is null ? "SITE_PORT=5080" : $"SITE_SECRETS_FOLDER={folder}");

        var run = _clone.RunScript(Script);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(run.Said, Does.Contain("SITE_SECRETS_FOLDER"));
            Assert.That(Directory.EnumerateFiles(_clone.Root, "secrets.*.env", SearchOption.AllDirectories), Is.Empty);
        });
    }

    /// <summary>One store that can't be read leaves both old files whole, the other site's too.</summary>
    [Test]
    public void OneStoreThatCantBeRead_LeavesBothOldFilesWhole()
    {
        string folder = Path.Combine(_clone.Elsewhere, "site-secrets");
        Directory.CreateDirectory(folder);
        string site = Path.Combine(folder, "secrets.site.env");
        string framework = Path.Combine(folder, "secrets.framework.env");
        File.WriteAllText(site, "OLD=site\n");
        File.WriteAllText(framework, "OLD=framework\n");
        _clone.WriteLines(EnvFile, $"SITE_SECRETS_FOLDER={folder}");
        _clone.WriteStore(FrameworkStore, "{ not json");

        var run = _clone.RunScript(Script);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(File.ReadAllText(site), Is.EqualTo("OLD=site\n"));
            Assert.That(File.ReadAllText(framework), Is.EqualTo("OLD=framework\n"));
        });
    }

    /// <summary>
    /// The sites' .env may stay in config/, and names only its folder and what the sites' compose file reads: any
    /// other name, a connection string or a salt too, or the folder only the door hands compose, stops the script.
    /// </summary>
    [TestCase("API_KEY")]
    [TestCase("MONGO_URL")]
    [TestCase("VISITOR_SALT")]
    [TestCase("SITE_STACK_SECRETS_FOLDER")]
    public void ANameComposeDoesntRead_InTheEnv_StopsTheScript(string name)
    {
        _clone.WriteLines(EnvFile, $"SITE_SECRETS_FOLDER={Path.Combine(_clone.Elsewhere, "s")}", $"{name}=hidden");

        var run = _clone.RunScript(Script);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(run.Said, Does.Contain(name).And.Not.Contain("hidden"));
            Assert.That(run.Said, Does.Not.Contain("git doesn't hold"), "the .env itself may stay");
        });
    }

    /// <summary>
    /// A folder a running container mounts, the coding stack's repositories say, stops the script before anything
    /// is written, since the container could read the files the moment they land.
    /// </summary>
    [Test]
    public void AFolderARunningContainerMounts_StopsTheScript()
    {
        string folder = Path.Combine(_clone.Elsewhere, "mounted", "site-secrets");
        _clone.FakeDocker(0, mounted: Path.Combine(_clone.Elsewhere, "mounted"));
        _clone.WriteLines(EnvFile, $"SITE_SECRETS_FOLDER={folder}");

        var run = _clone.RunScript(Script);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(run.Said, Does.Contain("mount"));
            Assert.That(Directory.Exists(folder), Is.False, "nothing written");
        });
    }

    /// <summary>
    /// A docker that can't say which containers run stops the script before anything is written, since a running
    /// one could mount the folder.
    /// </summary>
    [Test]
    public void ADockerThatCantSayWhatRuns_StopsTheScript()
    {
        string folder = Path.Combine(_clone.Elsewhere, "site-secrets");
        _clone.FakeDocker(0, listExit: 1);
        _clone.WriteLines(EnvFile, $"SITE_SECRETS_FOLDER={folder}");

        var run = _clone.RunScript(Script);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(run.Said, Does.Contain("docker"));
            Assert.That(Directory.Exists(folder), Is.False, "nothing written");
        });
    }

    /// <summary>The lines of a secrets file that name the sonnet profile's key.</summary>
    private static string[] SonnetLines(string text) =>
        [.. text.Split('\n').Where(line => line.StartsWith("Llm__Profiles__sonnet__ApiKey="))];

    /// <summary>The folder a case names, or none for a .env that doesn't set it.</summary>
    private string? FolderFor(string where) => where switch
    {
        "relative" => "site-secrets",
        "in the clone" => _clone.InClone("site-secrets"),
        "in another repository" => InAnotherRepository(),
        "missing" => null,
        _ => throw new ArgumentOutOfRangeException(nameof(where), where, "no such case")
    };

    /// <summary>A secrets folder inside a git repository that isn't the clone.</summary>
    private string InAnotherRepository()
    {
        string other = Path.Combine(_clone.Root, "other");
        _clone.Run("git", ["init", "--quiet", other]);
        return Path.Combine(other, "site-secrets");
    }
}
