using LouisAgent.Composition.Tools;
using LouisAgent.Packs.Git.Running;

namespace LouisAgent.Packs.Git.IntegrationTests;

/// <summary>
/// The git pack's reads are declared read-only and closed-world, so no read may run a program the repository's
/// configuration names. A repository is planted with every route git offers a read: a filesystem monitor, a clean
/// filter, an external diff driver and a textconv, each a script that leaves a mark when it runs. Every read then
/// runs on real git, and no mark may appear.
/// </summary>
[Category("Integration")]
public class GitReadsRunNoCodeTests
{
    private string _root = null!;
    private string _repo = null!;
    private string _marks = null!;
    private GitChangeTools _changes = null!;
    private GitHistoryTools _history = null!;

    /// <summary>
    /// A repository with each route planted, a file to hash and a file changed, staged and changed again.
    /// </summary>
    [SetUp]
    public void PlantTheRoutes()
    {
        _root = Path.Combine(Path.GetTempPath(), $"git-reads-{Guid.NewGuid():N}");
        _repo = Path.Combine(_root, "repo");
        _marks = Path.Combine(_root, "marks.txt");
        Directory.CreateDirectory(_repo);
        Outside.Tool(Git("init", "-q", "-b", "main").ExitCode == 0, "git isn't installed");
        foreach (var (key, value) in new[]
                 {
                     ("user.email", "test@example.com"), ("user.name", "Test"), ("commit.gpgsign", "false"),
                     ("core.autocrlf", "false"), ("maintenance.auto", "false"), ("gc.auto", "0"),
                 })
            Git("config", key, value);

        // The files and the attributes that send every file through the planted filter and diff driver.
        Write("same.txt", "a\n");
        Write("changed.txt", "one\n");
        Write(".gitattributes", "* filter=planted diff=planted\n");
        Git("add", ".");
        Git("commit", "-q", "-m", "Begin");

        // Each route runs a script that leaves its name in the marks file.
        Git("config", "core.fsmonitor", Script("fsmonitor"));
        Git("config", "filter.planted.clean", Script("clean"));
        Git("config", "diff.external", Script("external-diff"));
        Git("config", "diff.planted.textconv", Script("textconv"));

        // A staged change and a change on top of it, and a file whose time moved so git must hash it again.
        Write("changed.txt", "two\n");
        Git("add", "changed.txt");
        Write("changed.txt", "three\n");
        File.SetLastWriteTimeUtc(Path.Combine(_repo, "same.txt"), DateTime.UtcNow.AddMinutes(5));

        // The set-up's own git calls ran the routes too; only the read's marks count.
        File.Delete(_marks);

        var git = new GitRunner(_repo);
        _changes = new GitChangeTools(git);
        _history = new GitHistoryTools(git);
    }

    /// <summary>The folder goes, git's read-only object files with it.</summary>
    [TearDown]
    public void RemoveTheRepository()
    {
        foreach (string file in Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories))
            File.SetAttributes(file, FileAttributes.Normal);
        Directory.Delete(_root, recursive: true);
    }

    /// <summary>Each read of the git pack, by name.</summary>
    [TestCase(nameof(GitChangeTools.GetStatus))]
    [TestCase(nameof(GitChangeTools.HasUncommittedChanges))]
    [TestCase(nameof(GitChangeTools.DiffUnstaged))]
    [TestCase(nameof(GitChangeTools.DiffStaged))]
    [TestCase(nameof(GitHistoryTools.GetLog))]
    [TestCase(nameof(GitHistoryTools.ShowCommit))]
    [TestCase(nameof(GitHistoryTools.GetRepositoryInfo))]
    [TestCase(nameof(GitHistoryTools.Blame))]
    [TestCase(nameof(GitHistoryTools.FileHistory))]
    [TestCase(nameof(GitHistoryTools.SearchCommits))]
    public void ARead_RunsNoProgramTheRepositoryNames(string read)
    {
        Read(read);

        string ran = File.Exists(_marks) ? File.ReadAllText(_marks).Trim() : "";
        Assert.That(ran, Is.Empty, $"{read} ran the repository's planted programs");
    }

    /// <summary>The read asked for, with the arguments that reach every planted route.</summary>
    private void Read(string read)
    {
        _ = read switch
        {
            nameof(GitChangeTools.GetStatus) => _changes.GetStatus(),
            nameof(GitChangeTools.HasUncommittedChanges) => _changes.HasUncommittedChanges(),
            nameof(GitChangeTools.DiffUnstaged) => _changes.DiffUnstaged(),
            nameof(GitChangeTools.DiffStaged) => _changes.DiffStaged(),
            nameof(GitHistoryTools.GetLog) => _history.GetLog(),
            nameof(GitHistoryTools.ShowCommit) => _history.ShowCommit("HEAD"),
            nameof(GitHistoryTools.GetRepositoryInfo) => _history.GetRepositoryInfo(),
            nameof(GitHistoryTools.Blame) => _history.Blame("changed.txt"),
            nameof(GitHistoryTools.FileHistory) => _history.FileHistory("changed.txt"),
            nameof(GitHistoryTools.SearchCommits) => _history.SearchCommits(text: "Begin"),
            _ => throw new ArgumentOutOfRangeException(nameof(read), read, "not a read of the git pack"),
        };
    }

    /// <summary>A script that writes its name into the marks file when git runs it, and passes its input on.</summary>
    private string Script(string name)
    {
        string path = Path.Combine(_root, $"{name}.sh");
        string marks = _marks.Replace('\\', '/');
        File.WriteAllText(path, $"#!/bin/sh\necho {name} >> '{marks}'\ncat\n");
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        return path.Replace('\\', '/');
    }

    /// <summary>A file of the repository, written as given.</summary>
    private void Write(string file, string content) => File.WriteAllText(Path.Combine(_repo, file), content);

    /// <summary>Git run in the repository, for the test's own set-up.</summary>
    private ProcessRunner.Result Git(params string[] args) =>
        ProcessRunner.Run("git", args, _repo, TimeSpan.FromSeconds(30));
}
