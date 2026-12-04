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

    /// <summary>This test's clone, made fresh and removed after.</summary>
    private StackClone _clone = null!;

    /// <summary>A fresh clone for each test.</summary>
    [SetUp]
    public void SetUp() => _clone = StackClone.Create();

    /// <summary>Removes the clone.</summary>
    [TearDown]
    public void TearDown() => _clone.Dispose();

    /// <summary>A folder outside gets the file, each key as compose passes it, and nothing lands in the clone.</summary>
    [Test]
    public void AFolderOutsideEveryRepository_GetsTheFile_AndTheCloneNone()
    {
        string folder = Path.Combine(_clone.Outside, "secrets");
        _clone.WriteEnv($"SECRETS_FOLDER={folder}", $"REPOSITORIES_PATH={_clone.Repositories}");
        _clone.WriteStore(TwoSecrets);

        var run = _clone.RunSettings();

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero, run.Error);
            Assert.That(File.ReadAllLines(Path.Combine(folder, "secrets.env")),
                Does.Contain("Api__ApiKey=abc").And.Contain("Llm__Profiles__anthropic__ApiKey=k2"));
            Assert.That(Directory.GetFiles(folder), Has.Length.EqualTo(1), "no temporary file is left beside it");
            Assert.That(Path.Combine(_clone.Clone, "demos", "louis-agent", "secrets"), Does.Not.Exist);
            Assert.That(run.Output + run.Error, Does.Not.Contain("abc").And.Not.Contain("k2"), "no value is shown");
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
        _clone.WriteEnv(folder is null ? "OTHER=1" : $"SECRETS_FOLDER={folder}",
            $"REPOSITORIES_PATH={_clone.Repositories}");
        _clone.WriteStore(TwoSecrets);

        var run = _clone.RunSettings();

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(run.Error, Does.Contain("SECRETS_FOLDER"));
            Assert.That(Directory.EnumerateFiles(_clone.Root, "secrets.env", SearchOption.AllDirectories), Is.Empty);
        });
    }

    /// <summary>The same name in another case is the same folder where paths ignore case.</summary>
    [Test]
    [Platform(Exclude = "Linux", Reason = "Linux paths keep their case, so another case is another folder.")]
    public void AFolderInTheCloneInAnotherCase_StopsTheScript()
    {
        _clone.WriteEnv($"SECRETS_FOLDER={_clone.Clone.ToUpperInvariant()}{Path.DirectorySeparatorChar}secrets");
        _clone.WriteStore(TwoSecrets);

        var run = _clone.RunSettings();

        Assert.That(run.Error, Does.Contain("inside this repository"));
    }

    /// <summary>A link or junction that leads into the repositories is followed, and stops the script.</summary>
    [Test]
    public void AFolderThroughALinkIntoTheRepositories_StopsTheScript()
    {
        string link = Path.Combine(_clone.Outside, "link");
        MakeLink(link, _clone.Repositories);
        _clone.WriteEnv($"SECRETS_FOLDER={Path.Combine(link, "secrets")}", $"REPOSITORIES_PATH={_clone.Repositories}");
        _clone.WriteStore(TwoSecrets);

        var run = _clone.RunSettings();

        Assert.That(run.Error, Does.Contain("SECRETS_FOLDER").And.Contain("REPOSITORIES_PATH"));
    }

    /// <summary>
    /// The .env compose reads names no secret: the folder's own name passes the guard by its exact name, and any
    /// other name that says secret, key, token or password stops the script, named, its value never shown.
    /// </summary>
    [TestCase("MY_SECRETS_FOLDER")]
    [TestCase("API_KEY")]
    [TestCase("secrets_folder")]
    public void AnyOtherSecretName_InTheEnv_StopsTheScript(string name)
    {
        _clone.WriteEnv($"SECRETS_FOLDER={Path.Combine(_clone.Outside, "secrets")}", $"{name}=hidden-value");
        _clone.WriteStore(TwoSecrets);

        var run = _clone.RunSettings();

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(run.Error, Does.Contain(name).And.Not.Contain("hidden-value"));
        });
    }

    /// <summary>A store that can't be read leaves the last good file whole, with no temporary file beside it.</summary>
    [Test]
    public void AStoreThatCantBeRead_LeavesTheOldFileWhole()
    {
        string folder = Path.Combine(_clone.Outside, "secrets");
        Directory.CreateDirectory(folder);
        string file = Path.Combine(folder, "secrets.env");
        File.WriteAllText(file, "Api__ApiKey=old\n");
        _clone.WriteEnv($"SECRETS_FOLDER={folder}");
        _clone.WriteStore("{ not json");

        var run = _clone.RunSettings();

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
    public void OnLinux_TheFolderAndTheFile_AreTheOwnersAlone()
    {
        string folder = Path.Combine(_clone.Outside, "secrets");
        _clone.WriteEnv($"SECRETS_FOLDER={folder}");
        _clone.WriteStore(TwoSecrets);

        var run = _clone.RunSettings();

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
    public void OnLinux_AFolderOthersCanWrite_StopsTheScript()
    {
        string folder = Path.Combine(_clone.Outside, "secrets");
        Directory.CreateDirectory(folder);
        File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
                                     UnixFileMode.OtherWrite | UnixFileMode.OtherExecute);
        _clone.WriteEnv($"SECRETS_FOLDER={folder}");
        _clone.WriteStore(TwoSecrets);

        var run = _clone.RunSettings();

        Assert.Multiple(() =>
        {
            Assert.That(run.Error, Does.Contain("can be written by others"));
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
            "in the clone by .." => $"{_clone.Outside}{separator}..{separator}repos{separator}clone{separator}secrets",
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

    /// <summary>A folder that leads to another: on Windows a junction, which needs no rights, else a link.</summary>
    private void MakeLink(string link, string target)
    {
        if (!OperatingSystem.IsWindows())
        {
            Directory.CreateSymbolicLink(link, target);
            return;
        }

        var made = _clone.Run("cmd", ["/c", "mklink", "/J", link, target]);
        Assert.That(made.ExitCode, Is.Zero, made.Error);
    }
}
