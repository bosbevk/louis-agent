using LouisAgent.Abstractions.Tools;
using LouisAgent.Packs.Git.Running;
using LouisAgent.Testing;

namespace LouisAgent.Packs.Git.IntegrationTests;

/// <summary>
/// The git tools leave a secret file's content alone, as the file tools and the web app do: a diff lists the file
/// and shows none of it, however the diff was asked for, and a blame of one never runs. On real git, in a repository
/// that tracks a <c>.env</c> beside an ordinary file; skipped when git isn't installed.
/// </summary>
[Category("Integration")]
public class GitSecretFilesTests
{
    private string _repo = null!;
    private GitChangeTools _changes = null!;
    private GitHistoryTools _history = null!;

    [SetUp]
    public void SetUp()
    {
        _repo = Path.Combine(Path.GetTempPath(), "git-secrets-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(_repo, "config"));
        Outside.Tool(Git("init", "-q").ExitCode == 0, "git isn't installed");
        Git("config", "user.email", "test@example.com");
        Git("config", "user.name", "Test");
        Git("config", "commit.gpgsign", "false");
        Git("config", "core.autocrlf", "false");
        // No housekeeping in the background, which git starts by itself after a commit.
        Git("config", "maintenance.auto", "false");
        Git("config", "gc.auto", "0");

        Write("readme.md", "Hello\n");
        Write("config/.env", "TOKEN=first-secret\n");
        Git("add", "--", ".");
        Git("commit", "-q", "-m", "Start");
        Write("readme.md", "Hello\nWorld\n");
        Write("config/.env", "TOKEN=second-secret\n");

        var git = new GitRunner(_repo, ChildAccount.Host);
        _changes = new GitChangeTools(git);
        _history = new GitHistoryTools(git);
    }

    [TearDown]
    public void TearDown()
    {
        // git makes its object files read-only; clear that so the folder can go.
        foreach (string file in Directory.EnumerateFiles(_repo, "*", SearchOption.AllDirectories))
            File.SetAttributes(file, FileAttributes.Normal);
        Directory.Delete(_repo, recursive: true);
    }

    /// <summary>The whole workspace's diff lists the secret file and shows the other file's change only.</summary>
    [Test]
    public void DiffUnstaged_OfEverything_ListsTheSecretFile_AndShowsNoneOfIt()
    {
        string diff = _changes.DiffUnstaged();

        Assert.That(diff, Does.Contain("+World").And.Contain("config/.env"));
        Assert.That(diff, Does.Not.Contain("TOKEN"));
    }

    /// <summary>A path that takes the secret file in without naming it, a folder or a dot, shows none of it.</summary>
    [TestCase(".")]
    [TestCase("config")]
    public void DiffUnstaged_OfAFolder_ShowsNoneOfTheSecretFile(string path) =>
        Assert.That(_changes.DiffUnstaged(path), Does.Contain("config/.env").And.Not.Contain("TOKEN"));

    /// <summary>What is staged is hidden the same way.</summary>
    [Test]
    public void DiffStaged_ListsTheSecretFile_AndShowsNoneOfIt()
    {
        Git("add", "--", ".");

        string diff = _changes.DiffStaged();

        Assert.That(diff, Does.Contain("+World").And.Contain("config/.env"));
        Assert.That(diff, Does.Not.Contain("TOKEN"));
    }

    /// <summary>Asked for the secret file by name, a diff is refused and says why, and git never runs.</summary>
    [Test]
    public void ADiff_OfTheSecretFileByName_IsRefused()
    {
        string unstaged = _changes.DiffUnstaged("config/.env");
        string staged = _changes.DiffStaged("config/.env");

        Assert.That(unstaged, Does.Contain("filePath").And.Contain("secret file").And.Not.Contain("TOKEN"));
        Assert.That(staged, Is.EqualTo(unstaged));
    }

    /// <summary>A blame shows every line of a file, so a secret file's is refused; another file's still runs.</summary>
    [Test]
    public void Blame_OfTheSecretFile_IsRefused_AndOfAnotherFileRuns()
    {
        Assert.That(_history.Blame("config/.env"),
            Does.Contain("relativePath").And.Contain("secret file").And.Not.Contain("TOKEN"));
        Assert.That(_history.Blame("readme.md"), Does.Contain("Hello"));
    }

    private ProcessRunner.Result Git(params string[] args) =>
        ProcessRunner.Run("git", args, _repo, TimeSpan.FromSeconds(30), ChildAccount.Host);

    private void Write(string file, string content) => File.WriteAllText(Path.Combine(_repo, file), content);
}
