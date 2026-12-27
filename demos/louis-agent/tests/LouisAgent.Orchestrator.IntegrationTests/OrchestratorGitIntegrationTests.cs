using LouisAgent.Abstractions.Tools;
using System.Diagnostics;
using LouisAgent.Core.Pricing.Rates;
using LouisAgent.Core.Usage.Records;
using LouisAgent.Core.Usage.Reports;
using LouisAgent.Orchestrator.Client;
using LouisAgent.Orchestrator.Comms;
using LouisAgent.Orchestrator.Tools;
using LouisAgent.Orchestrator.Tools.Checks;
using LouisAgent.Packs.Triage.Feed;
using LouisAgent.Testing;

namespace LouisAgent.Orchestrator.IntegrationTests;

/// <summary>
/// The orchestrator's checks against a real git repository: a fix's commit is verified on its branch, and a run
/// returns to main whatever a fix left behind. They need git, and skip without it.
/// </summary>
[Category("Integration")]
public class OrchestratorGitIntegrationTests
{
    /// <summary>This test's repository, made fresh and removed after.</summary>
    private string _dir = null!;

    /// <summary>A fresh folder for each test.</summary>
    [SetUp]
    public void SetUp()
    {
        _dir = Path.Combine(Path.GetTempPath(), "orchestrator-tests-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(_dir);
    }

    /// <summary>Removes the repository, git's read-only objects too, and the scripts planted beside it.</summary>
    [TearDown]
    public void TearDown()
    {
        // git marks objects read-only on Windows
        foreach (var file in new DirectoryInfo(_dir).EnumerateFiles("*", SearchOption.AllDirectories))
            file.Attributes = FileAttributes.Normal;
        Directory.Delete(_dir, recursive: true);

        // The planted scripts and their marks sit beside it, out of the repository's reach.
        foreach (string file in Directory.EnumerateFiles(Path.GetTempPath(), $"{Path.GetFileName(_dir)}-*"))
            File.Delete(file);
    }

    /// <summary>
    /// A commit on the fix branch verifies; one on main, one that doesn't exist, and an argument that isn't a commit
    /// don't.
    /// </summary>
    [Test]
    public void VerifyFixCommit_PassesForACommitOnTheFixBranch_AndFailsForOneOnMain()
    {
        Outside.Tool(GitAvailable(), "git is not installed");
        InitRepo();
        string mainCommit = Git("rev-parse", "HEAD");
        Git("switch", "-c", "fix/order-total-abc123");
        File.WriteAllText(Path.Combine(_dir, "a.txt"), "two");
        Git("commit", "-am", "fix");
        string fixCommit = Git("rev-parse", "HEAD");

        var checks = Checks();
        Assert.That(checks.VerifyFixCommit(fixCommit, "fix/order-total-abc123"),
            Does.EndWith("VERIFIED" + Environment.NewLine).And.Not.Contain("FAIL"));
        Assert.That(checks.VerifyFixCommit(mainCommit, "fix/order-total-abc123"),
            Does.Contain("FAIL commit is not on main").And.Contain("NOT VERIFIED"));
        Assert.That(checks.VerifyFixCommit("deadbeef", "fix/order-total-abc123"), Does.Contain("FAIL commit exists"));
        Assert.That(checks.VerifyFixCommit("--all", "fix/x"), Does.StartWith("Error"));
    }

    /// <summary>
    /// The verdict reads the repository and runs nothing it names: a file monitor that answers "nothing changed", a
    /// hook run when the index is written, and a clean filter each stay silent, and the change they would hide fails
    /// the clean tree's check.
    /// </summary>
    [Test]
    public void VerifyFixCommit_RunsNoProgramTheRepositoryNames_AndSeesAChangeOneWouldHide()
    {
        Outside.Tool(GitAvailable(), "git is not installed");
        InitRepo();
        Git("switch", "-c", "fix/order-total-abc123");
        File.WriteAllText(Path.Combine(_dir, "a.txt"), "two");
        Git("commit", "-am", "fix");
        string fixCommit = Git("rev-parse", "HEAD");

        // Every route a read could run: the monitor, the index's hook, and a clean filter named by the info attributes.
        Git("config", "core.fsmonitor", Script("fsmonitor", "printf 'planted-token\\0'"));
        Git("config", "filter.planted.clean", Script("clean", "cat"));
        File.WriteAllText(Path.Combine(_dir, ".git", "info", "attributes"), "a.txt filter=planted\n");
        string hooks = Path.Combine(_dir, ".git", "hooks");
        Directory.CreateDirectory(hooks);
        File.Copy(Script("post-index-change", "true"), Path.Combine(hooks, "post-index-change"), overwrite: true);
        MakeRunnable(Path.Combine(hooks, "post-index-change"));

        // A change of the same length, which the monitor would hide, and the set-up's own marks dropped.
        File.WriteAllText(Path.Combine(_dir, "a.txt"), "tri");
        File.Delete(Marks);

        string report = Checks().VerifyFixCommit(fixCommit, "fix/order-total-abc123");

        string ran = File.Exists(Marks) ? File.ReadAllText(Marks).Trim() : "";
        Assert.Multiple(() =>
        {
            Assert.That(ran, Is.Empty, "the verdict ran the repository's planted programs");
            Assert.That(report, Does.Contain("FAIL working tree is clean").And.Contain("NOT VERIFIED"));
        });
    }

    /// <summary>
    /// When git can't read the repository's configuration, the programs it names can't be turned off, so no read runs
    /// and the verdict fails saying why.
    /// </summary>
    [Test]
    public void VerifyFixCommit_OnAConfigurationGitCantRead_RunsNoRead_AndSaysWhy()
    {
        Outside.Tool(GitAvailable(), "git is not installed");
        InitRepo();
        string commit = Git("rev-parse", "HEAD");
        File.AppendAllText(Path.Combine(_dir, ".git", "config"), "[broken\n");

        string report = Checks().VerifyFixCommit(commit, "main");

        Assert.That(report, Does.Contain("FAIL commit exists: Not run: git's configuration couldn't be read")
            .And.Contain("NOT VERIFIED"));
    }

    /// <summary>
    /// A setting that names a secret file stops both the verdict and the way back to main, and neither shows a line of
    /// it.
    /// </summary>
    [Test]
    public void ASettingThatNamesASecret_StopsGit_AndShowsNoneOfIt()
    {
        Outside.Tool(GitAvailable(), "git is not installed");
        InitRepo();
        string commit = Git("rev-parse", "HEAD");
        File.WriteAllText(Path.Combine(_dir, ".env"), "* made-up@\n");
        Git("config", "core.attributesFile", ".env");

        string report = Checks().VerifyFixCommit(commit, "main");
        string? back = Tools(FeedWith()).ReturnToMain();

        Assert.That(report, Does.Contain("names a secret file").And.Not.Contain("made-up"));
        Assert.That(back, Does.Contain("names a secret file").And.Not.Contain("made-up"));
    }

    /// <summary>
    /// The list of settings is read from git's output alone: a line on its error output, as its trace writes, leaves a
    /// setting that names a secret file refused.
    /// </summary>
    [Test]
    public void ALineOnGitsErrorOutput_IsNoPartOfTheSettings()
    {
        Outside.Tool(GitAvailable(), "git is not installed");
        InitRepo();
        string commit = Git("rev-parse", "HEAD");
        File.WriteAllText(Path.Combine(_dir, ".env"), "* made-up@\n");
        Git("config", "core.attributesFile", ".env");
        // The machine's own settings are left out, so that the repository's is the first git lists.
        string none = Path.Combine(_dir, "none");
        File.WriteAllText(none, "");
        var variables = new Dictionary<string, string>
        {
            ["GIT_TRACE"] = "1",
            ["GIT_CONFIG_SYSTEM"] = none,
            ["GIT_CONFIG_GLOBAL"] = none,
        };

        string report = WithVariables(variables, () => Checks().VerifyFixCommit(commit, "main"));

        Assert.That(report, Does.Contain("names a secret file").And.Not.Contain("made-up"));
    }

    /// <summary>What this gives while the variables are set, each put back after.</summary>
    private static string WithVariables(Dictionary<string, string> variables, Func<string> run)
    {
        var before = variables.Keys.ToDictionary(name => name, Environment.GetEnvironmentVariable);
        foreach (var (name, value) in variables) Environment.SetEnvironmentVariable(name, value);
        try
        {
            return run();
        }
        finally
        {
            foreach (var (name, value) in before) Environment.SetEnvironmentVariable(name, value);
        }
    }

    /// <summary>Going back to main stashes what a fix left uncommitted, under a name that says where from.</summary>
    [Test]
    public void ReturnToMain_StashesLeftoversAndChecksOutMain()
    {
        Outside.Tool(GitAvailable(), "git is not installed");
        InitRepo();
        Git("switch", "-c", "fix/half-done");
        File.WriteAllText(Path.Combine(_dir, "a.txt"), "unfinished");

        Assert.That(Tools(FeedWith()).ReturnToMain(), Is.Null);
        Assert.That(Git("rev-parse", "--abbrev-ref", "HEAD"), Is.EqualTo("main"));
        Assert.That(Git("stash", "list"), Does.Contain("uncommitted changes left on fix/half-done"));
    }

    /// <summary>A repository on main with one commit, ignoring the service's logs.</summary>
    private void InitRepo()
    {
        Git("init", "-b", "main");
        Git("config", "user.email", "test@localhost");
        Git("config", "user.name", "test");
        File.WriteAllText(Path.Combine(_dir, "a.txt"), "one");
        File.WriteAllText(Path.Combine(_dir, ".gitignore"),
            "errors.jsonl\nstate/\n"); // like the service's ignored logs/
        Git("add", ".");
        Git("commit", "-m", "initial");
    }

    /// <summary>A feed over an error log holding these lines, already read.</summary>
    private JsonLinesErrorFeed FeedWith(params string[] events)
    {
        string log = Path.Combine(_dir, "errors.jsonl");
        File.WriteAllLines(log, events);
        var feed = new JsonLinesErrorFeed(log, Path.Combine(_dir, "state"));
        feed.ReadNew();
        return feed;
    }

    /// <summary>The methods these tests' service has runbooks for.</summary>
    private static readonly HashSet<string> Methods = ["get-order", "order-total", "refund"];

    /// <summary>The orchestrator's settings over this test's repository.</summary>
    private OrchestratorOptions Options() => new()
    {
        ServiceRoot = _dir,
        StateDirectory = Path.Combine(_dir, "state"),
        ReplayErrorsDirectory = Path.Combine(_dir, "replay"),
        SkillsDirectory = Path.Combine(AppContext.BaseDirectory, "Skills"),
    };

    /// <summary>The comms log in this test's folder.</summary>
    private CommsLog Comms() => new(Path.Combine(_dir, "state", "agent-comms.md"));

    /// <summary>The orchestrator's tools over this feed, with a client pointed at nothing.</summary>
    private ServiceTools Tools(JsonLinesErrorFeed feed)
    {
        var client = new LouisAgentClient(new HttpClient { BaseAddress = new Uri("http://127.0.0.1:1") }, null);
        return new ServiceTools(Options(), ChildAccount.Host, feed, client, Methods, Comms());
    }

    /// <summary>The checks of a fix, over the same repository and methods.</summary>
    private FixChecks Checks() => new(Options(), ChildAccount.Host, Methods, Comms());

    /// <summary>Runs git in the repository and hands back what it printed.</summary>
    private string Git(params string[] args)
    {
        var psi = new ProcessStartInfo("git")
        {
            WorkingDirectory = _dir,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (string arg in args) psi.ArgumentList.Add(arg);
        using var process = Process.Start(psi)!;
        string output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return output.Trim();
    }

    /// <summary>Where a planted program leaves its name when git runs it, beside the repository.</summary>
    private string Marks => $"{_dir}-marks.txt";

    /// <summary>A script that leaves its name in the marks file when run, then does what is asked of it.</summary>
    private string Script(string name, string then)
    {
        string path = $"{_dir}-{name}.sh";
        File.WriteAllText(path, $"#!/bin/sh\necho {name} >> '{Marks.Replace('\\', '/')}'\n{then}\n");
        MakeRunnable(path);
        return path.Replace('\\', '/');
    }

    /// <summary>Lets the owner run a script, where the file system keeps that right.</summary>
    private static void MakeRunnable(string path)
    {
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    /// <summary>Whether git runs on this machine at all.</summary>
    private static bool GitAvailable()
    {
        try
        {
            using var process =
                Process.Start(new ProcessStartInfo("git", "--version") { RedirectStandardOutput = true })!;
            process.WaitForExit();
            return process.ExitCode == 0;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }
}
