using System.Runtime.Versioning;
using LouisAgent.Testing.Secrets;

namespace LouisAgent.Coding.Catalog.IntegrationTests.Docker;

/// <summary>
/// The coding stack's settings script writes its secrets file into the folder config/.env names, and only when that
/// folder, as it really resolves, is outside this repository, outside REPOSITORIES_PATH and outside any git work
/// tree; the file is written whole or not at all, and the .env names no secret but the folder's own name.
/// </summary>
[Category("Integration")]
public class SettingsScriptTests
{
    /// <summary>Two secrets, as the store holds them.</summary>
    private const string TwoSecrets = """{ "Api:ApiKey": "abc", "Llm:Profiles:anthropic:ApiKey": "k2" }""";

    /// <summary>The script under test, and the module it imports.</summary>
    private const string Script = "demos/louis-agent/docker/settings.ps1";

    private const string Module = "src/tools/StackSecrets";

    /// <summary>The .env compose reads, which names the folder.</summary>
    private const string EnvFile = "demos/louis-agent/config/.env";

    /// <summary>This test's clone, made fresh and removed after.</summary>
    private StackClone _clone = null!;

    /// <summary>A fresh clone for each test.</summary>
    [SetUp]
    public void SetUp() => _clone = StackClone.Create(Script, Module);

    /// <summary>Removes the clone.</summary>
    [TearDown]
    public void TearDown() => _clone.Dispose();

    /// <summary>
    /// A folder outside gets the file, each key as compose passes it, and nothing lands in the clone.
    /// </summary>
    [Test]
    public void AFolderOutsideEveryRepository_GetsTheFile_AndTheCloneNone()
    {
        const string apiValue = "fixture-private-api-value";
        const string modelValue = "fixture-private-model-value";
        string folder = Path.Combine(_clone.Elsewhere, "abc-secrets");
        WriteEnv($"SECRETS_FOLDER={folder}", $"REPOSITORIES_PATH={_clone.Repositories}");
        WriteStore(TwoSecrets.Replace("abc", apiValue, StringComparison.Ordinal)
            .Replace("k2", modelValue, StringComparison.Ordinal));

        var run = RunSettings();

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(File.ReadAllLines(Path.Combine(folder, "secrets.env")),
                Does.Contain($"Api__ApiKey={apiValue}").And.Contain($"Llm__Profiles__anthropic__ApiKey={modelValue}"));
            Assert.That(Directory.GetFiles(folder), Has.Length.EqualTo(1), "no temporary file is left beside it");
            Assert.That(Path.Combine(_clone.Clone, "demos", "louis-agent", "secrets"), Does.Not.Exist);
            Assert.That(run.Output + run.Said, Does.Not.Contain(apiValue).And.Not.Contain(modelValue),
                "no value is shown");
        });
    }

    /// <summary>
    /// A folder that isn't absolute, or resolves inside the clone, inside REPOSITORIES_PATH or inside another
    /// repository, by `..` too, stops the script, naming the setting, and nothing is written anywhere.
    /// </summary>
    [TestCase("relative")]
    [TestCase("in the clone")]
    [TestCase("in the clone by ..")]
    [TestCase("loose under the repositories")]
    [TestCase("in another repository")]
    [TestCase("missing")]
    public void AFolderThatIsntSafe_StopsTheScript_AndNothingIsWritten(string where)
    {
        string? folder = FolderFor(where);
        WriteEnv(folder is null ? "LLM_PROFILE=anthropic" : $"SECRETS_FOLDER={folder}",
            $"REPOSITORIES_PATH={_clone.Repositories}");
        WriteStore(TwoSecrets);

        var run = RunSettings();

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(run.Said, Does.Contain("SECRETS_FOLDER"));
            Assert.That(Directory.EnumerateFiles(_clone.Root, "secrets.env", SearchOption.AllDirectories), Is.Empty);
        });
    }

    /// <summary>The same name in another case is the same folder where paths ignore case.</summary>
    [Test]
    [Platform(Exclude = "Linux", Reason = "Linux paths keep their case, so another case is another folder.")]
    public void AFolderInTheCloneInAnotherCase_StopsTheScript()
    {
        WriteEnv($"SECRETS_FOLDER={_clone.Clone.ToUpperInvariant()}{Path.DirectorySeparatorChar}secrets");
        WriteStore(TwoSecrets);

        var run = RunSettings();

        Assert.That(run.Said, Does.Contain("inside this repository"));
    }

    /// <summary>A link or junction that leads into the repositories is followed, and stops the script.</summary>
    [Test]
    public void AFolderThroughALinkIntoTheRepositories_StopsTheScript()
    {
        string link = Path.Combine(_clone.Elsewhere, "link");
        _clone.MakeLink(link, _clone.Repositories);
        WriteEnv($"SECRETS_FOLDER={Path.Combine(link, "secrets")}", $"REPOSITORIES_PATH={_clone.Repositories}");
        WriteStore(TwoSecrets);

        var run = RunSettings();

        Assert.That(run.Said, Does.Contain("SECRETS_FOLDER").And.Contain("REPOSITORIES_PATH"));
    }

    /// <summary>
    /// The .env compose reads names only the folder and what the compose file reads: any other name, one like the
    /// folder's, a connection string, a salt, or the folder only the door hands compose, stops the script, named, its
    /// value never shown.
    /// </summary>
    [TestCase("MY_SECRETS_FOLDER")]
    [TestCase("API_KEY")]
    [TestCase("secrets_folder")]
    [TestCase("MONGO_URL")]
    [TestCase("VISITOR_SALT")]
    [TestCase("STACK_SECRETS_FOLDER")]
    public void AnyOtherName_InTheEnv_StopsTheScript(string name)
    {
        WriteEnv($"SECRETS_FOLDER={Path.Combine(_clone.Elsewhere, "secrets")}", $"{name}=hidden-value");
        WriteStore(TwoSecrets);

        var run = RunSettings();

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(run.Said, Does.Contain(name).And.Not.Contain("hidden-value"));
        });
    }

    /// <summary>
    /// A folder a running container mounts stops the script before anything is written, whatever config/.env says
    /// REPOSITORIES_PATH is, since the container could read the file the moment it lands.
    /// </summary>
    [Test]
    public void AFolderARunningContainerMounts_StopsTheScript()
    {
        string mounted = Path.Combine(_clone.Elsewhere, "mounted");
        string folder = Path.Combine(mounted, "secrets");
        _clone.FakeDocker(0, mounted: mounted);
        WriteEnv($"SECRETS_FOLDER={folder}");
        WriteStore(TwoSecrets);

        var run = RunSettings();

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(run.Said, Does.Contain("mount"));
            Assert.That(Directory.Exists(folder), Is.False, "nothing written");
        });
    }

    /// <summary>
    /// A container that mounts a folder in a form the check can't compare, a WSL share here, stops the script, naming
    /// the form, since whether the folder lies under it is unknown.
    /// </summary>
    [Test]
    public void AMountInAFormTheCheckCantRead_StopsTheScript()
    {
        string folder = Path.Combine(_clone.Elsewhere, "secrets");
        const string share = @"\\wsl.localhost\Ubuntu\home";
        _clone.FakeDocker(0, mounted: share);
        WriteEnv($"SECRETS_FOLDER={folder}");
        WriteStore(TwoSecrets);

        var run = RunSettings();

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(run.Said, Does.Contain(share));
            Assert.That(Directory.Exists(folder), Is.False, "nothing written");
        });
    }

    /// <summary>
    /// A container that mounts a whole drive, which Docker Desktop shows by the path its own Linux machine reaches
    /// the drive by, mounts the folder too, so it stops the script.
    /// </summary>
    [Test]
    [Platform(Exclude = "Linux", Reason = "Docker Desktop's paths for a Windows drive are Windows'.")]
    public void AContainerThatMountsTheWholeDrive_StopsTheScript()
    {
        string folder = Path.Combine(_clone.Elsewhere, "secrets");
        string drive = char.ToLowerInvariant(Path.GetPathRoot(folder)![0]).ToString();
        _clone.FakeDocker(0, mounted: $"/run/desktop/mnt/host/{drive}");
        WriteEnv($"SECRETS_FOLDER={folder}");
        WriteStore(TwoSecrets);

        var run = RunSettings();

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
        string folder = Path.Combine(_clone.Elsewhere, "secrets");
        _clone.FakeDocker(0, listExit: 1);
        WriteEnv($"SECRETS_FOLDER={folder}");
        WriteStore(TwoSecrets);

        var run = RunSettings();

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(run.Said, Does.Contain("docker"));
            Assert.That(Directory.Exists(folder), Is.False, "nothing written");
        });
    }

    /// <summary>
    /// A path that names a folder another way than a plain drive path, a device or a share, stops the script, since
    /// it could reach a mounted folder no comparison of names would catch.
    /// </summary>
    [TestCase(@"\\?\")]
    [TestCase(@"\\localhost\")]
    [Platform(Exclude = "Linux", Reason = "Device and share paths are Windows'.")]
    public void AFolderNamedAnotherWay_StopsTheScript(string prefix)
    {
        string plain = Path.Combine(_clone.Elsewhere, "secrets");
        string other = prefix == @"\\?\" ? $@"\\?\{plain}" : $@"\\localhost\{plain[0]}${plain[2..]}";
        WriteEnv($"SECRETS_FOLDER={other}");
        WriteStore(TwoSecrets);

        var run = RunSettings();

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(run.Said, Does.Contain("plain"));
            Assert.That(Directory.Exists(plain), Is.False, "nothing written");
        });
    }

    /// <summary>A store that can't be read leaves the last good file whole, with no temporary file beside it.</summary>
    [Test]
    public void AStoreThatCantBeRead_LeavesTheOldFileWhole()
    {
        string folder = Path.Combine(_clone.Elsewhere, "secrets");
        Directory.CreateDirectory(folder);
        string file = Path.Combine(folder, "secrets.env");
        File.WriteAllText(file, "Api__ApiKey=old\n");
        WriteEnv($"SECRETS_FOLDER={folder}");
        WriteStore("{ not json");

        var run = RunSettings();

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(File.ReadAllText(file), Is.EqualTo("Api__ApiKey=old\n"));
            Assert.That(Directory.GetFiles(folder), Has.Length.EqualTo(1));
        });
    }

    /// <summary>On Linux the folder it makes is its owner's alone, and so is the file.</summary>
    [Test]
    [Platform(Exclude = "Win", Reason = "Windows has no Unix file modes.")]
    [UnsupportedOSPlatform("windows")]
    public void OnLinux_TheFolderAndTheFile_AreTheOwnersAlone()
    {
        string folder = Path.Combine(_clone.Elsewhere, "secrets");
        WriteEnv($"SECRETS_FOLDER={folder}");
        WriteStore(TwoSecrets);

        var run = RunSettings();

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(File.GetUnixFileMode(folder), Is.EqualTo(UnixFileMode.UserRead | UnixFileMode.UserWrite |
                                                                  UnixFileMode.UserExecute));
            Assert.That(File.GetUnixFileMode(Path.Combine(folder, "secrets.env")),
                Is.EqualTo(UnixFileMode.UserRead | UnixFileMode.UserWrite));
        });
    }

    /// <summary>On Linux a folder others can write is refused, since they could swap the file for their own.</summary>
    [Test]
    [Platform(Exclude = "Win", Reason = "Windows has no Unix file modes.")]
    [UnsupportedOSPlatform("windows")]
    public void OnLinux_AFolderOthersCanWrite_StopsTheScript()
    {
        string folder = Path.Combine(_clone.Elsewhere, "secrets");
        Directory.CreateDirectory(folder);
        File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
                                     UnixFileMode.OtherWrite | UnixFileMode.OtherExecute);
        WriteEnv($"SECRETS_FOLDER={folder}");
        WriteStore(TwoSecrets);

        var run = RunSettings();

        Assert.Multiple(() =>
        {
            Assert.That(run.Said, Does.Contain("can be written by others"));
            Assert.That(Path.Combine(folder, "secrets.env"), Does.Not.Exist);
        });
    }

    /// <summary>The folder a case names, or none for a .env that doesn't set it.</summary>
    private string? FolderFor(string where)
    {
        char separator = Path.DirectorySeparatorChar;
        return where switch
        {
            "relative" => "secrets",
            "in the clone" => Path.Combine(_clone.Clone, "secrets"),
            "in the clone by .." =>
                $"{_clone.Elsewhere}{separator}..{separator}repos{separator}clone{separator}secrets",
            "loose under the repositories" => Path.Combine(_clone.Repositories, "loose", "secrets"),
            "in another repository" => InAnotherRepository(),
            "missing" => null,
            _ => throw new ArgumentOutOfRangeException(nameof(where), where, "no such case")
        };
    }

    /// <summary>A secrets folder in a git repository that is neither the clone nor under the repositories.</summary>
    private string InAnotherRepository()
    {
        string other = Path.Combine(_clone.Root, "other");
        _clone.Run("git", ["init", "--quiet", other]);
        return Path.Combine(other, "secrets");
    }

    /// <summary>Writes the stack's config/.env, one line each.</summary>
    private void WriteEnv(params string[] lines)
    {
        // The stack can't run without its repositories folder, so a test that names none gets the clone's.
        bool named = lines.Any(line => line.StartsWith("REPOSITORIES_PATH"));
        _clone.WriteLines(EnvFile, named ? lines : [.. lines, $"REPOSITORIES_PATH={_clone.Repositories}"]);
    }

    /// <summary>Keeps these secrets in the coding programs' store.</summary>
    private void WriteStore(string json) => _clone.WriteStore(DeveloperSecrets.Id, json);

    /// <summary>Runs the stack's settings script.</summary>
    private ScriptRun RunSettings() => _clone.RunScript(Script);
}
