using LouisAgent.Testing.Secrets;

namespace LouisAgent.Coding.Catalog.IntegrationTests.Docker;

/// <summary>
/// The coding stack's up.ps1 is the one way a repository workflow runs its compose. It hands compose the checked
/// secrets folder, and while a file named like a secret lies anywhere under REPOSITORIES_PATH, in a repository or
/// loose, it names each one and lets only commands that start nothing through. What compose prints, and how it ends,
/// pass through untouched.
/// </summary>
[Category("Integration")]
public class UpScriptTests
{
    private const string Script = "demos/louis-agent/docker/up.ps1";

    private const string Module = "src/tools/StackSecrets/StackSecrets.psm1";

    private const string EnvFile = "demos/louis-agent/config/.env";

    /// <summary>What the stand-in docker ends with, so its pass-through is seen.</summary>
    private const int ComposesExit = 7;

    /// <summary>This test's clone, made fresh and removed after.</summary>
    private StackClone _clone = null!;

    /// <summary>The folder config/.env names, outside every repository.</summary>
    private string _folder = null!;

    /// <summary>A fresh clone with a safe folder, and a stand-in docker.</summary>
    [SetUp]
    public void SetUp()
    {
        _clone = StackClone.Create(Script, Module);
        _folder = Path.Combine(_clone.Elsewhere, "secrets");
        _clone.WriteLines(EnvFile, $"SECRETS_FOLDER={_folder}", $"REPOSITORIES_PATH={_clone.Repositories}");
        _clone.FakeDocker(ComposesExit);
    }

    /// <summary>Removes the clone.</summary>
    [TearDown]
    public void TearDown() => _clone.Dispose();

    /// <summary>
    /// With nothing found, compose gets its file and .env by their full paths, then the arguments as given; what it
    /// prints is all stdout holds, and its exit code is the script's.
    /// </summary>
    [Test]
    public void WithNothingFound_ComposeRuns_AsGiven()
    {
        var run = _clone.RunScript(Script, "run", "--rm", "-T", "acp-server");

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ComposesExit), run.Error);
            Assert.That(run.Output, Is.EqualTo($"compose says hello{Environment.NewLine}"), "nothing of its own");
            Assert.That(_clone.DockerArgs, Is.EqualTo(new[]
            {
                "compose", "-f", _clone.InClone("demos/louis-agent/docker/docker-compose.yml"),
                "--env-file", _clone.InClone(EnvFile), "run", "--rm", "-T", "acp-server"
            }));
        });
    }

    /// <summary>A folder the shell already set, inside a repository, is replaced by the checked one.</summary>
    [Test]
    public void AFolderTheShellSet_IsReplacedByTheCheckedOne()
    {
        _clone.Inherited["STACK_SECRETS_FOLDER"] = _clone.InClone("demos/louis-agent/secrets");

        _clone.RunScript(Script, "up", "-d");

        Assert.That(_clone.DockerFolders, Is.EqualTo($"{_folder}|"));
    }

    /// <summary>
    /// A repositories folder the shell already set is replaced by the one the door scanned, so compose mounts the
    /// folder that was looked through, never another.
    /// </summary>
    [Test]
    public void ARepositoriesFolderTheShellSet_IsReplacedByTheScannedOne()
    {
        string unscanned = Path.Combine(_clone.Elsewhere, "unscanned");
        Directory.CreateDirectory(unscanned);
        _clone.Inherited["REPOSITORIES_PATH"] = unscanned;

        var run = _clone.RunScript(Script, "up", "-d");

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ComposesExit), run.Error);
            Assert.That(_clone.DockerRepositories, Is.EqualTo(_clone.Repositories));
        });
    }

    /// <summary>
    /// A repositories folder the .env names relatively, or in a line the door can't read, stops it before compose
    /// runs: compose would resolve or read it otherwise than the door, and mount a folder nobody scanned.
    /// </summary>
    [TestCase("REPOSITORIES_PATH=../../repositories")]
    [TestCase("export REPOSITORIES_PATH=/somewhere")]
    [TestCase("REPOSITORIES_PATH: /somewhere")]
    public void ARepositoriesFolderTheDoorCantPin_StopsIt(string line)
    {
        _clone.WriteLines(EnvFile, $"SECRETS_FOLDER={_folder}", line);

        var run = _clone.RunScript(Script, "up", "-d");

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(_clone.DockerArgs, Is.Empty);
            Assert.That(run.Said, Does.Contain("REPOSITORIES_PATH"));
        });
    }

    /// <summary>
    /// A file named like a secret, in another repository, loose under the repositories or in this clone's old folder,
    /// is named, never read, and stops a start before compose runs.
    /// </summary>
    [TestCase("other/.env.secrets")]
    [TestCase("loose/secrets.site.env")]
    [TestCase("clone/demos/louis-agent/secrets/secrets.env")]
    [TestCase("other/certs/server.pem")]
    public void AFileNamedLikeASecret_IsNamed_AndStopsAStart(string under)
    {
        string file = Plant(under);

        var run = _clone.RunScript(Script, "up", "-d");

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(run.Said, Does.Contain(file).And.Not.Contain("planted-value"));
            Assert.That(_clone.DockerArgs, Is.Empty, "compose never ran");
        });
    }

    /// <summary>While one is found, a command that starts nothing still runs.</summary>
    [TestCase("down")]
    [TestCase("stop")]
    [TestCase("build")]
    [TestCase("config")]
    [TestCase("ps")]
    [TestCase("logs")]
    [TestCase("images")]
    public void WhileOneIsFound_ACommandThatStartsNothing_Runs(string command)
    {
        Plant("other/.env.secrets");

        var run = _clone.RunScript(Script, command);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ComposesExit), run.Error);
            Assert.That(_clone.DockerArgs, Does.Contain(command));
        });
    }

    /// <summary>While one is found, a command that starts something, or one not known, is refused.</summary>
    [TestCase("up")]
    [TestCase("run")]
    [TestCase("start")]
    [TestCase("restart")]
    [TestCase("exec")]
    [TestCase("create")]
    [TestCase("frobnicate")]
    public void WhileOneIsFound_ACommandThatStarts_IsRefused(string command)
    {
        Plant("other/.env.secrets");

        var run = _clone.RunScript(Script, command);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(_clone.DockerArgs, Is.Empty);
        });
    }

    /// <summary>
    /// The command is the first word that is no option and no option's value, so a profile named like a command
    /// that starts nothing doesn't let a start through, and one named like a start doesn't stop a teardown.
    /// </summary>
    [TestCase("up", "--profile", "down", "up", "-d")]
    [TestCase("run", "-p", "stop", "--project-directory", "ps", "run", "api")]
    [TestCase("down", "--profile", "up", "down")]
    public void WhileOneIsFound_AnOptionsValue_IsNotTheCommand(string command, params string[] arguments)
    {
        Plant("other/.env.secrets");

        var run = _clone.RunScript(Script, arguments);

        bool refused = command != "down";
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, refused ? Is.Not.Zero : Is.EqualTo(ComposesExit), run.Error);
            Assert.That(_clone.DockerArgs, refused ? Is.Empty : Does.Contain(command));
            Assert.That(run.Said, refused ? Does.Contain($"before '{command}'") : Does.Not.Contain("before '"));
        });
    }

    /// <summary>
    /// What is not a kept secret passes: the stack's own .env when it names none, an example, and a file git holds.
    /// </summary>
    [Test]
    public void WhatHoldsNoKeptSecret_Passes()
    {
        Plant("other/config/.env.example");
        Plant("other/secrets.json");
        _clone.Run("git", ["-C", Path.Combine(_clone.Repositories, "other"), "add", "secrets.json"]);

        var run = _clone.RunScript(Script, "up", "-d");

        Assert.That(run.ExitCode, Is.EqualTo(ComposesExit), run.Error);
    }

    /// <summary>
    /// Another repository's config/.env is no stack's own, so it is named and stops a start whatever it holds, a
    /// connection string that names no word of a secret too.
    /// </summary>
    [Test]
    public void AnotherRepositorysConfigEnv_IsNamed_AndStopsAStart()
    {
        string file = Plant("other/config/.env");
        File.WriteAllText(file, "DATABASE_URL=postgres://planted-value@host/db\n");

        var run = _clone.RunScript(Script, "up", "-d");

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(run.Said, Does.Contain(file).And.Not.Contain("planted-value"));
            Assert.That(_clone.DockerArgs, Is.Empty);
        });
    }

    /// <summary>
    /// A package restored into a Python environment is not a kept secret, so its certificates don't stop a start;
    /// the walk never goes into such a folder.
    /// </summary>
    [Test]
    public void APackagesCertificate_DoesNotStopAStart()
    {
        Plant("other/.venv/Lib/site-packages/certifi/cacert.pem");

        var run = _clone.RunScript(Script, "up", "-d");

        Assert.That(run.ExitCode, Is.EqualTo(ComposesExit), run.Error);
    }

    /// <summary>
    /// The stack's .env names only its folder and what its compose file reads; any other name, or the folder only
    /// the door hands compose, stops every command, named, its value never shown.
    /// </summary>
    [TestCase("MONGO_URL")]
    [TestCase("VISITOR_SALT")]
    [TestCase("STACK_SECRETS_FOLDER")]
    public void ANameComposeDoesntRead_InTheEnv_StopsIt(string name)
    {
        _clone.WriteLines(EnvFile, $"SECRETS_FOLDER={_folder}", $"REPOSITORIES_PATH={_clone.Repositories}",
            $"{name}=hidden-value");

        var run = _clone.RunScript(Script, "ps");

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(run.Said, Does.Contain(name).And.Not.Contain("hidden-value"));
            Assert.That(_clone.DockerArgs, Is.Empty);
        });
    }

    /// <summary>
    /// This clone's sites' .env, which the agent's containers can read too, passes while it names only what the
    /// sites' compose file reads, and stops a start once it names anything else.
    /// </summary>
    [TestCase("SITE_SECRETS_FOLDER=/elsewhere/site-secrets", true)]
    [TestCase("MONGO_URL=mongodb://planted-value@host", false)]
    public void TheSitesEnvInThisClone_IsHeldToWhatItsComposeReads(string line, bool passes)
    {
        _clone.WriteLines("src/site/config/.env", line);

        var run = _clone.RunScript(Script, "up", "-d");

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero, run.Error);
            Assert.That(_clone.DockerArgs, passes ? Is.Not.Empty : Is.Empty, "whether compose ran");
            Assert.That(run.Said, passes ? Is.Empty : Does.Contain("MONGO_URL").And.Not.Contain("planted-value"));
        });
    }

    /// <summary>A file under the repositories, in a repository of its own when its folder is named "other".</summary>
    private string Plant(string under)
    {
        string file = Path.GetFullPath(Path.Combine(_clone.Repositories, under));
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        if (under.StartsWith("other/", StringComparison.Ordinal))
            _clone.Run("git", ["init", "--quiet", Path.Combine(_clone.Repositories, "other")]);
        File.WriteAllText(file, "KEY=planted-value\n");
        return file;
    }
}
