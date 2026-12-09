using LouisAgent.Abstractions.Tools;

namespace LouisAgent.Packs.Files.IntegrationTests;

/// <summary>
/// In a git repository, a text search reads what git would show: tracked files and new ones, never what the
/// repository ignores, unless the model asks for those too. Git runs as a read, so a file monitor the repository's
/// configuration names never runs.
/// </summary>
[Category("Integration")]
public class WorkspaceSearchToolsGitTests
{
    /// <summary>The text every file holds.</summary>
    private const string Needle = "needle-in-the-tree";

    private string _root = null!;
    private string _marks = null!;

    /// <summary>
    /// A repository that ignores <c>data/</c>, with the text in a tracked file, a new file and an ignored one.
    /// </summary>
    [SetUp]
    public void MakeTheRepository()
    {
        _root = Path.Combine(Path.GetTempPath(), $"search-git-{Guid.NewGuid():N}");
        _marks = Path.Combine(Path.GetTempPath(), $"search-git-marks-{Guid.NewGuid():N}.txt");
        Directory.CreateDirectory(Path.Combine(_root, "src"));
        Directory.CreateDirectory(Path.Combine(_root, "data"));
        Outside.Tool(Git("init", "-q", "-b", "main").ExitCode == 0, "git isn't installed");

        Write(".gitignore", "data/\n");
        Write("src/Tracked.cs", $"// {Needle}\n");
        Git("add", ".");
        Write("src/New.cs", $"// {Needle}\n");
        Write("data/Ignored.json", $"\"{Needle}\"\n");
    }

    [TearDown]
    public void RemoveTheRepository()
    {
        foreach (string file in Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories))
            File.SetAttributes(file, FileAttributes.Normal);
        Directory.Delete(_root, recursive: true);
        File.Delete(_marks);
    }

    /// <summary>The tracked file and the new one are found; the ignored one isn't.</summary>
    [Test]
    public void ASearch_SkipsWhatTheRepositoryIgnores()
    {
        string found = Tools().SearchWorkspace(Needle);

        Assert.Multiple(() =>
        {
            Assert.That(found, Does.Contain("Tracked.cs").And.Contain("New.cs"));
            Assert.That(found, Does.Not.Contain("Ignored.json"));
        });
    }

    /// <summary>A find by name lists the tracked file and the new one, never one the repository ignores.</summary>
    [Test]
    public void AFind_SkipsWhatTheRepositoryIgnores()
    {
        string found = Tools().FindFiles("*");

        Assert.Multiple(() =>
        {
            Assert.That(found, Does.Contain("Tracked.cs").And.Contain("New.cs"));
            Assert.That(found, Does.Not.Contain("Ignored.json"));
        });
    }

    /// <summary>Find and search can return tracked files without opening an unrelated ignored directory.</summary>
    [Test]
    public void AListedWalk_DoesNotEnterAnIgnoredDirectory()
    {
        if (!OperatingSystem.IsLinux())
        {
            Outside.Tool(false, "Linux directory permissions");
            return;
        }
        string ignored = Path.Combine(_root, "data");
        UnixFileMode before = File.GetUnixFileMode(ignored);
        try
        {
            File.SetUnixFileMode(ignored, UnixFileMode.None);
            Assert.Multiple(() =>
            {
                Assert.That(Tools().FindFiles("*.cs"), Does.Contain("Tracked.cs"));
                Assert.That(Tools().SearchWorkspace(Needle), Does.Contain("Tracked.cs"));
            });
        }
        finally
        {
            File.SetUnixFileMode(ignored, before);
        }
    }

    /// <summary>Without a usable Git list, find and search keep walking the workspace normally.</summary>
    [TestCase(false)]
    [TestCase(true)]
    public void WithoutAGitList_OrdinaryFilesAreStillRead(bool brokenRepository)
    {
        var directory = Directory.CreateTempSubdirectory("search-without-list-");
        try
        {
            if (brokenRepository)
                File.WriteAllText(Path.Combine(directory.FullName, ".git"), "gitdir: unavailable-git-directory\n");
            File.WriteAllText(Path.Combine(directory.FullName, "ordinary.txt"), Needle);
            var tools = new WorkspaceSearchTools(directory.FullName, ChildAccount.Host);
            Assert.Multiple(() =>
            {
                Assert.That(tools.FindFiles("*.txt"), Does.Contain("ordinary.txt"));
                Assert.That(tools.SearchWorkspace(Needle), Does.Contain("ordinary.txt"));
            });
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    /// <summary>Asked for them, a find lists the ignored files too.</summary>
    [Test]
    public void AFindThatAsks_ListsTheIgnoredFilesToo()
    {
        string found = Tools().FindFiles("*", includeIgnored: true);

        Assert.That(found, Does.Contain("Tracked.cs").And.Contain("New.cs").And.Contain("Ignored.json"));
    }

    /// <summary>A find in a folder inside the repository skips what it ignores the same way.</summary>
    [Test]
    public void AFindInAFolderOfTheRepository_SkipsWhatItIgnores()
    {
        Write("src/Made.g.cs", "// made\n");
        Write(".gitignore", "data/\n*.g.cs\n");

        string found = Tools().FindFiles("*.cs", searchPath: "src");

        Assert.That(found, Does.Contain("Tracked.cs").And.Not.Contain("Made.g.cs"));
    }

    /// <summary>Asked for them, the search reads the ignored files too.</summary>
    [Test]
    public void ASearchThatAsks_ReadsTheIgnoredFilesToo()
    {
        string found = Tools().SearchWorkspace(Needle, includeIgnored: true);

        Assert.That(found, Does.Contain("Tracked.cs").And.Contain("New.cs").And.Contain("Ignored.json"));
    }

    /// <summary>
    /// A folder inside the repository is searched the same way, its hits named from the workspace's root.
    /// </summary>
    [Test]
    public void AFolderInTheRepository_IsSearchedTheSameWay()
    {
        Write("src/Made.g.cs", $"// {Needle}\n");
        Write(".gitignore", "data/\n*.g.cs\n");

        string found = Tools().SearchWorkspace(Needle, searchPath: "src");

        Assert.Multiple(() =>
        {
            Assert.That(found, Does.Contain(Path.Combine("src", "Tracked.cs")));
            Assert.That(found, Does.Not.Contain("Made.g.cs"));
        });
    }

    /// <summary>A file monitor the repository's configuration names never runs when the search asks git.</summary>
    [Test]
    public void TheRepositorysFileMonitor_NeverRuns()
    {
        Git("config", "core.fsmonitor", Script("fsmonitor"));

        string found = Tools().SearchWorkspace(Needle);

        Assert.Multiple(() =>
        {
            Assert.That(found, Does.Contain("Tracked.cs").And.Not.Contain("Ignored.json"), "git listed the files");
            Assert.That(File.Exists(_marks), Is.False, "the monitor ran");
        });
    }

    /// <summary>The search tools over the repository, running git as the host's own user.</summary>
    private WorkspaceSearchTools Tools() => new(_root, ChildAccount.Host);

    /// <summary>A file of the repository, written as given.</summary>
    private void Write(string file, string content) => File.WriteAllText(Path.Combine(_root, file), content);

    /// <summary>A script that writes its name into the marks file when git runs it.</summary>
    private string Script(string name)
    {
        string path = Path.Combine(Path.GetTempPath(), $"{name}-{Guid.NewGuid():N}.sh");
        string marks = _marks.Replace('\\', '/');
        File.WriteAllText(path, $"#!/bin/sh\necho {name} >> '{marks}'\n");
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        return path.Replace('\\', '/');
    }

    /// <summary>Git run in the repository, for the test's own set-up.</summary>
    private ProcessRunner.Result Git(params string[] args) =>
        ProcessRunner.Run("git", args, _root, TimeSpan.FromSeconds(30), ChildAccount.Host);
}
