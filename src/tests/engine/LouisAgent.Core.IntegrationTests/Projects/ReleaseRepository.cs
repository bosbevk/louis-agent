using System.Diagnostics;
using LouisAgent.Abstractions.Tools.Scripts;

namespace LouisAgent.Core.IntegrationTests.Projects;

/// <summary>
/// A throwaway git repository laid out like the framework's, with packages, their release tags and an origin/main,
/// where the release finder runs as the publish workflow runs it. Git reads none of the machine's config, and the
/// repository goes with the test.
/// </summary>
internal sealed class ReleaseRepository : IDisposable
{
    /// <summary>Where the finder is, in this repository and in the throwaway one.</summary>
    private const string Finder = ".github/scripts/find-releases.sh";

    private const string AuthorName = "Release Test";
    private const string AuthorEmail = "release-test@example.com";

    /// <summary>A build file that sets nothing.</summary>
    private const string EmptyProject = "<Project>\n</Project>\n";

    /// <summary>The packages, each in a folder of its own, with the packages it references.</summary>
    private static readonly Package[] Packages =
    [
        new("LouisAgent.A", []),
        new("LouisAgent.B", ["LouisAgent.A"]),
        new("LouisAgent.D", ["LouisAgent.B"]),
        new("LouisAgent.C", []),
        new("LouisAgent.C.Evals", [])
    ];

    /// <summary>The releases tagged on the first commit.</summary>
    private static readonly string[] FirstReleases =
    [
        "LouisAgent.A-0.1.0", "LouisAgent.B-0.1.0", "LouisAgent.D-0.1.0", "LouisAgent.C-0.9.0",
        "LouisAgent.C.Evals-0.1.0"
    ];

    /// <summary>The release tagged on the second commit, whose version sorts below the first's as plain text.</summary>
    private const string SecondRelease = "LouisAgent.C-0.10.0";

    /// <summary>A source file of C.</summary>
    private const string FileOfC = "LouisAgent.C/Change.cs";

    private readonly string _root;
    private readonly string _bash;
    private int _changes;

    private ReleaseRepository(string root, string bash)
    {
        _root = root;
        _bash = bash;
    }

    /// <summary>
    /// The packages and the shared build files in a first commit, released, then a change to C, released too, where
    /// origin/main stands. Skips the test where there is no bash.
    /// </summary>
    public static ReleaseRepository Create()
    {
        string? bash = BashRunner.FindBash(null);
        Outside.Tool(bash is not null, "bash is not installed");
        string finder = Path.Combine(TestPaths.RepoRoot, Finder);
        if (!File.Exists(finder)) Assert.Fail("find-releases.sh is not there");

        var repository = new ReleaseRepository(Directory.CreateTempSubdirectory("release-repository-").FullName, bash!);
        try
        {
            repository.Lay(finder);
            return repository;
        }
        catch
        {
            repository.Dispose();
            throw;
        }
    }

    /// <summary>A new commit on main that changes C, which origin/main now holds.</summary>
    public void CommitOnMain() => CommitOnMain("fix(c): a change on main", FileOfC);

    /// <summary>A new commit on main under this message that changes the file, which origin/main now holds.</summary>
    public void CommitOnMain(string message, string file)
    {
        Change(file);
        Commit(message);
        MoveOriginMain();
    }

    /// <summary>
    /// A change to the file committed under this message on a branch, then merged into main by a merge commit, as a
    /// pull request is.
    /// </summary>
    public void MergeIntoMain(string message, string file)
    {
        Git("checkout", "-q", "-b", "merged");
        Change(file);
        Commit(message);
        Git("checkout", "-q", "main");
        Git("merge", "-q", "--no-ff", "-m", "Merge pull request #1 from merged", "merged");
        MoveOriginMain();
    }

    /// <summary>A new commit on a branch of its own, which origin/main doesn't hold.</summary>
    public void CommitOffMain()
    {
        Git("checkout", "-q", "-b", "unmerged");
        Change(FileOfC);
        Commit("fix(c): a change nobody merged");
    }

    /// <summary>Goes back to main, from a branch nobody merged.</summary>
    public void ReturnToMain() => Git("checkout", "-q", "main");

    /// <summary>A package that is new on main, with no tag yet.</summary>
    public void AddPackage(string name)
    {
        WritePackage(new Package(name, []));
        Commit($"feat: the package {name}");
        MoveOriginMain();
    }

    /// <summary>Goes back to the commit before this one, which origin/main still holds.</summary>
    public void StepBack() => Git("checkout", "-q", "HEAD~1");

    /// <summary>Tags the commit the repository is on.</summary>
    public void Tag(string name) => Git("tag", name);

    /// <summary>Takes every release tag away, as a checkout that fetched none has it.</summary>
    public void RemoveTags() => Git(["tag", "-d", .. FirstReleases, SecondRelease]);

    /// <summary>Runs the finder there, through bash, as the workflow does; with no mode it gets no argument.</summary>
    public ScriptRun FindReleases(string? mode)
    {
        var start = StartOf(_bash);
        start.ArgumentList.Add(Finder);
        if (mode is not null) start.ArgumentList.Add(mode);
        return ScriptRun.Of(start);
    }

    /// <summary>
    /// Runs the script of one of the workflow's steps there for these releases, with <c>bash -e</c>, as GitHub does.
    /// </summary>
    public ScriptRun RunStep(string script, string releases = "")
    {
        string path = Path.Combine(_root, "step.sh");
        File.WriteAllText(path, script);

        var start = StartOf(_bash);
        start.ArgumentList.Add("-e");
        start.ArgumentList.Add(path);
        start.Environment["RELEASES"] = releases;
        start.Environment["GITHUB_OUTPUT"] = StepOutputs;
        return ScriptRun.Of(start);
    }

    /// <summary>What the step handed on to later jobs, each as its name, an equals sign and its value.</summary>
    public string[] ReadStepOutputs() => File.Exists(StepOutputs) ? File.ReadAllLines(StepOutputs) : [];

    /// <summary>The tags on the commit the repository is on, by name.</summary>
    public string[] ReadTagsOnTheCommit() =>
        Git("tag", "--points-at", "HEAD", "--sort=refname").Split('\n', StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Removes the repository; git makes its object files read-only, so that is cleared first.</summary>
    public void Dispose()
    {
        if (!Directory.Exists(_root)) return;
        foreach (string file in Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories))
            File.SetAttributes(file, FileAttributes.Normal);
        Directory.Delete(_root, recursive: true);
    }

    /// <summary>Where the repository's files are.</summary>
    private string Folder => Path.Combine(_root, "repository");

    /// <summary>A home folder of its own, so git finds no config of the person running the test.</summary>
    private string Home => Path.Combine(_root, "home");

    /// <summary>The file a step writes its outputs to.</summary>
    private string StepOutputs => Path.Combine(_root, "outputs");

    /// <summary>An empty file in place of the machine's global git config.</summary>
    private string GlobalConfig => Path.Combine(_root, "gitconfig");

    /// <summary>Writes the files, commits them, tags the releases and sets origin/main.</summary>
    private void Lay(string finder)
    {
        Directory.CreateDirectory(Folder);
        Directory.CreateDirectory(Home);
        File.WriteAllText(GlobalConfig, "");
        Git("init", "-q", "-b", "main");
        // No housekeeping in the background, which git starts by itself after a commit.
        Git("config", "gc.auto", "0");
        Git("config", "maintenance.auto", "false");

        Write("Directory.Build.props", EmptyProject);
        Write("Directory.Build.targets", EmptyProject);
        Write("src/web/FrameworkSass.props", EmptyProject);
        Write("docs/x.md", "A doc no package packs.\n");
        foreach (var package in Packages) WritePackage(package);
        Write("LouisAgent.A.Tests/LouisAgent.A.Tests.csproj", ProjectFile("false", ["LouisAgent.A"]));
        Directory.CreateDirectory(Path.Combine(Folder, ".github", "scripts"));
        File.Copy(finder, Path.Combine(Folder, Finder));
        Commit("feat: the first packages");
        foreach (string release in FirstReleases) Tag(release);

        CommitOnMain("fix(c): the next release of C", FileOfC);
        Tag(SecondRelease);
    }

    /// <summary>Moves origin/main to the commit the repository is on.</summary>
    private void MoveOriginMain() => Git("update-ref", "refs/remotes/origin/main", "HEAD");

    /// <summary>Writes a package's project file, in a folder of the package's name.</summary>
    private void WritePackage(Package package) =>
        Write($"{package.Name}/{package.Name}.csproj", ProjectFile("true", package.References));

    /// <summary>
    /// A project file that links the doc without packing it, with its references written as the solution writes them,
    /// with backslashes.
    /// </summary>
    private static string ProjectFile(string packable, string[] references)
    {
        var lines = references.Select(name => $"""    <ProjectReference Include="..\{name}\{name}.csproj" />""");
        return $"""
                <Project Sdk="Microsoft.NET.Sdk">
                  <PropertyGroup>
                    <IsPackable>{packable}</IsPackable>
                  </PropertyGroup>
                  <ItemGroup>
                    <None Include="..\docs\x.md" Link="docs\x.md" />
                {string.Join("\n", lines)}
                  </ItemGroup>
                </Project>

                """;
    }

    /// <summary>Changes a file, new or there already, by a line of its own.</summary>
    private void Change(string file) => File.AppendAllText(MakeRoomFor(file), $"// Change {++_changes}.\n");

    /// <summary>Writes a file of the repository.</summary>
    private void Write(string file, string text) => File.WriteAllText(MakeRoomFor(file), text);

    /// <summary>Makes the folder a file goes in, and hands back the file's whole path.</summary>
    private string MakeRoomFor(string file)
    {
        string path = Path.Combine(Folder, file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        return path;
    }

    /// <summary>Commits every change in the folder.</summary>
    private void Commit(string message)
    {
        Git("add", "-A");
        Git("commit", "-q", "-m", message);
    }

    /// <summary>
    /// Runs git in the repository, with its arguments as a list, and hands back what it wrote; one that fails stops the
    /// test.
    /// </summary>
    private string Git(params string[] arguments)
    {
        var start = StartOf("git");
        foreach (string argument in arguments) start.ArgumentList.Add(argument);
        var run = ScriptRun.Of(start);
        if (run.ExitCode != 0)
            throw new InvalidOperationException($"git {string.Join(' ', arguments)} failed: {run.Error}");
        return run.Output;
    }

    /// <summary>A program started in the repository, with git told to read only the repository's own config.</summary>
    private ProcessStartInfo StartOf(string program)
    {
        var start = new ProcessStartInfo(program)
        {
            WorkingDirectory = Folder,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        // No git setting of the test's own process reaches it, such as a repository a hook was started in.
        var inherited = start.Environment.Keys.Where(key => key.StartsWith("GIT_", StringComparison.OrdinalIgnoreCase));
        foreach (string key in inherited.ToList()) start.Environment.Remove(key);
        start.Environment["HOME"] = Home;
        start.Environment["GIT_CONFIG_NOSYSTEM"] = "1";
        start.Environment["GIT_CONFIG_GLOBAL"] = GlobalConfig;
        start.Environment["GIT_AUTHOR_NAME"] = AuthorName;
        start.Environment["GIT_AUTHOR_EMAIL"] = AuthorEmail;
        start.Environment["GIT_COMMITTER_NAME"] = AuthorName;
        start.Environment["GIT_COMMITTER_EMAIL"] = AuthorEmail;
        return start;
    }

    /// <summary>A package: its name, which is its folder's, and the packages it references.</summary>
    private sealed record Package(string Name, string[] References);
}
