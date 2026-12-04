using LouisAgent.Abstractions.Tools;
using LouisAgent.Packs.Git.Running;

namespace LouisAgent.Packs.Git.IntegrationTests;

/// <summary>
/// The git pack's reads are declared read-only and closed-world, so no read may run a program the repository's
/// configuration names. A repository is planted with every route: a filesystem monitor, an external diff, and in each
/// of the three places attributes come from (the tracked <c>.gitattributes</c>, <c>.git/info/attributes</c> and the
/// file <c>core.attributesFile</c> names) a filter with its clean, smudge and process programs and a diff driver with
/// its textconv and command, each a script that leaves its name when it runs. Every read runs on real git, gives its
/// usual answer, and leaves no name.
/// </summary>
[Category("Integration")]
public class GitReadsRunNoCodeTests
{
    /// <summary>Where attributes come from, each naming the drivers of its own file.</summary>
    private static readonly string[] Sources = ["tracked", "info", "global", "a=b"];

    /// <summary>The program keys of a filter driver and of a diff driver.</summary>
    private static readonly string[] DriverKeys =
        ["filter.{0}.clean", "filter.{0}.smudge", "filter.{0}.process", "diff.{0}.textconv", "diff.{0}.command"];

    private string _root = null!;
    private string _repo = null!;
    private string _marks = null!;
    private GitChangeTools _changes = null!;
    private GitHistoryTools _history = null!;

    /// <summary>
    /// A repository with every route planted, a file per source changed in the working tree, and one staged.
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

        // A file for each source, a tracked .gitattributes naming the tracked one's drivers, and a line-ending rule.
        foreach (string source in Sources) Write($"{source}.txt", "one\n");
        Write("ending.txt", "a\n");
        Write(".gitattributes", "tracked.txt filter=tracked diff=tracked\nending.txt text eol=lf\n");
        Git("add", ".");
        Git("commit", "-q", "-m", "Begin");

        // The other two sources, each naming its own file's drivers.
        Directory.CreateDirectory(Path.Combine(_repo, ".git", "info"));
        File.WriteAllText(Path.Combine(_repo, ".git", "info", "attributes"),
            "info.txt filter=info diff=info\na=b.txt filter=a=b diff=a=b\n");
        string global = Path.Combine(_root, "global-attributes");
        File.WriteAllText(global, "global.txt filter=global diff=global\n");
        Git("config", "core.attributesFile", global.Replace('\\', '/'));

        // Every program each source's drivers can run, the monitor and the external diff.
        foreach (string source in Sources)
            foreach (string key in DriverKeys)
                Git("config", string.Format(key, source), Script($"{source}-{key.Split('.')[^1]}"));
        Git("config", "core.fsmonitor", Script("fsmonitor"));
        Git("config", "diff.external", Script("external-diff"));

        // Each file changed to text of the same length, so git has to read it through its filter to compare, and the
        // tracked one staged first.
        Write("tracked.txt", "two\n");
        Git("add", "tracked.txt");
        foreach (string source in Sources) Write($"{source}.txt", "two\n");

        // The set-up's own git calls ran the routes too; only the read's marks count.
        File.Delete(_marks);

        var git = new GitRunner(_repo, ChildAccount.Host);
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

    /// <summary>Each read of the git pack, by name, and words its usual answer holds.</summary>
    [TestCase(nameof(GitChangeTools.GetStatus), "info.txt")]
    [TestCase(nameof(GitChangeTools.HasUncommittedChanges), "global.txt")]
    [TestCase(nameof(GitChangeTools.DiffUnstaged), "+two")]
    [TestCase(nameof(GitChangeTools.DiffStaged), "tracked.txt")]
    [TestCase(nameof(GitHistoryTools.GetLog), "Begin")]
    [TestCase(nameof(GitHistoryTools.ShowCommit), "Begin")]
    [TestCase(nameof(GitHistoryTools.GetRepositoryInfo), "info.txt")]
    [TestCase(nameof(GitHistoryTools.Blame), "two")]
    [TestCase(nameof(GitHistoryTools.FileHistory), "Begin")]
    [TestCase(nameof(GitHistoryTools.SearchCommits), "Begin")]
    public void ARead_GivesItsAnswer_AndRunsNoProgramTheRepositoryNames(string read, string answerHolds)
    {
        string answer = Read(read);

        string ran = File.Exists(_marks) ? File.ReadAllText(_marks).Trim() : "";
        Assert.Multiple(() =>
        {
            Assert.That(ran, Is.Empty, $"{read} ran the repository's planted programs");
            Assert.That(answer, Does.Contain(answerHolds), $"{read} didn't give its usual answer");
        });
    }

    /// <summary>
    /// The repository's own line-ending rule still shapes a read: a file written with CRLF that the rule stores as LF
    /// has no difference to show.
    /// </summary>
    [Test]
    public void ADiff_FollowsTheRepositorysLineEndingRule()
    {
        Write("ending.txt", "a\r\n");

        string diff = _changes.DiffUnstaged("ending.txt");

        Assert.That(diff, Does.Not.Contain("diff --git"));
    }

    /// <summary>
    /// When git can't read its configuration, the driver programs can't be listed to turn off, so the read doesn't run
    /// and says why; no key being set is not such a failure.
    /// </summary>
    [Test]
    public void AConfigurationGitCantRead_StopsTheRead()
    {
        File.AppendAllText(Path.Combine(_repo, ".git", "config"), "[broken\n");

        string status = _changes.GetStatus();

        Assert.Multiple(() =>
        {
            Assert.That(status, Does.StartWith("Not run: git's configuration couldn't be read"));
            Assert.That(File.Exists(_marks), Is.False, "the read ran the repository's planted programs");
        });
    }

    /// <summary>
    /// A submodule keeps its own configuration, which the superproject's list of driver programs never sees, and the
    /// superproject's can ask for a submodule's diff in full: no read runs the submodule's programs, and a moved
    /// submodule still shows.
    /// </summary>
    [Test]
    public void ASubmodulesOwnPrograms_RunOnNoRead()
    {
        string source = Path.Combine(_root, "sub-source");
        Directory.CreateDirectory(source);
        GitIn(source, "init", "-q", "-b", "main");
        SetIdentity(source);
        File.WriteAllText(Path.Combine(source, "inside.txt"), "one\n");
        GitIn(source, "add", ".");
        GitIn(source, "commit", "-q", "-m", "Inside");
        Git("-c", "protocol.file.allow=always", "submodule", "add", "-q", source.Replace('\\', '/'), "sub");
        Git("commit", "-q", "-m", "Sub");

        // The submodule's own drivers, a commit that moves it, and a change to read through its filter.
        string sub = Path.Combine(_repo, "sub");
        SetIdentity(sub);
        GitIn(sub, "config", "filter.inner.clean", Script("sub-clean"));
        GitIn(sub, "config", "diff.inner.textconv", Script("sub-textconv"));
        File.WriteAllText(Path.Combine(sub, ".gitattributes"), "* filter=inner diff=inner\n");
        GitIn(sub, "add", ".");
        GitIn(sub, "commit", "-q", "-m", "Moved");
        File.WriteAllText(Path.Combine(sub, "inside.txt"), "two\n");
        Git("config", "diff.submodule", "diff");
        File.Delete(_marks);

        string status = _changes.GetStatus();
        string[] others =
        [
            _changes.HasUncommittedChanges(), _changes.DiffUnstaged(), _changes.DiffStaged(),
            _history.ShowCommit("HEAD"), _history.GetRepositoryInfo(),
        ];

        string ran = File.Exists(_marks) ? File.ReadAllText(_marks).Trim() : "";
        Assert.Multiple(() =>
        {
            Assert.That(ran, Is.Empty, "a read ran the submodule's own programs");
            Assert.That(status, Does.Contain("sub"), "the moved submodule didn't show");
            Assert.That(others, Has.Length.EqualTo(5));
        });
    }

    /// <summary>The read asked for, with the arguments that reach every planted route.</summary>
    private string Read(string read) => read switch
    {
        nameof(GitChangeTools.GetStatus) => _changes.GetStatus(),
        nameof(GitChangeTools.HasUncommittedChanges) => _changes.HasUncommittedChanges(),
        nameof(GitChangeTools.DiffUnstaged) => _changes.DiffUnstaged(),
        nameof(GitChangeTools.DiffStaged) => _changes.DiffStaged(),
        nameof(GitHistoryTools.GetLog) => _history.GetLog(),
        nameof(GitHistoryTools.ShowCommit) => _history.ShowCommit("HEAD"),
        nameof(GitHistoryTools.GetRepositoryInfo) => _history.GetRepositoryInfo(),
        nameof(GitHistoryTools.Blame) => _history.Blame("info.txt"),
        nameof(GitHistoryTools.FileHistory) => _history.FileHistory("info.txt"),
        nameof(GitHistoryTools.SearchCommits) => _history.SearchCommits(text: "Begin"),
        _ => throw new ArgumentOutOfRangeException(nameof(read), read, "not a read of the git pack"),
    };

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

    /// <summary>Git run in another folder, for the test's own set-up.</summary>
    private static void GitIn(string folder, params string[] args) =>
        ProcessRunner.Run("git", args, folder, TimeSpan.FromSeconds(30), ChildAccount.Host);

    /// <summary>A name and an address to commit with, in a repository of the test's own.</summary>
    private static void SetIdentity(string folder)
    {
        GitIn(folder, "config", "user.email", "test@example.com");
        GitIn(folder, "config", "user.name", "Test");
    }

    /// <summary>Git run in the repository, for the test's own set-up.</summary>
    private ProcessRunner.Result Git(params string[] args) =>
        ProcessRunner.Run("git", args, _repo, TimeSpan.FromSeconds(30), ChildAccount.Host);
}
