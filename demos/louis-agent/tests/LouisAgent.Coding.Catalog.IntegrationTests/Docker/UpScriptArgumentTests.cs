using LouisAgent.Testing.Secrets;

namespace LouisAgent.Coding.Catalog.IntegrationTests.Docker;

/// <summary>
/// The coding stack's up.ps1 hands compose only its own file, .env and project folder, and lets run and exec take
/// only the options it knows, since another compose file, a bind mount, a host file read into the environment or a
/// copy into a container would each reach a host folder the door never checked.
/// </summary>
[Category("Integration")]
public class UpScriptArgumentTests
{
    private const string Script = "demos/louis-agent/docker/up.ps1";

    private const string Module = "src/tools/StackSecrets/StackSecrets.psm1";

    private const string EnvFile = "demos/louis-agent/config/.env";

    /// <summary>What the stand-in docker ends with, so a run that reached compose is seen.</summary>
    private const int ComposesExit = 7;

    /// <summary>This test's clone, made fresh and removed after.</summary>
    private StackClone _clone = null!;

    /// <summary>A fresh clone with a safe folder, and a stand-in docker.</summary>
    [SetUp]
    public void SetUp()
    {
        _clone = StackClone.Create(Script, Module);
        string folder = Path.Combine(_clone.Elsewhere, "secrets");
        _clone.WriteLines(EnvFile, $"SECRETS_FOLDER={folder}", $"REPOSITORIES_PATH={_clone.Repositories}");
        _clone.FakeDocker(ComposesExit);
    }

    /// <summary>Removes the clone.</summary>
    [TearDown]
    public void TearDown() => _clone.Dispose();

    /// <summary>
    /// A compose file, an env file or a project folder of the caller's, in any way compose reads one, a hidden alias
    /// too, and any option before the command the door doesn't know, stops the door before compose runs, naming it.
    /// </summary>
    [TestCase("-f", "override.yml", "up", "-d")]
    [TestCase("-foverride.yml", "up", "-d")]
    [TestCase("-f=override.yml", "up", "-d")]
    [TestCase("--file", "override.yml", "up", "-d")]
    [TestCase("--file=override.yml", "up", "-d")]
    [TestCase("--env-file", "other.env", "up", "-d")]
    [TestCase("--env-file=other.env", "up", "-d")]
    [TestCase("--project-directory", "/elsewhere", "up", "-d")]
    [TestCase("--project-directory=/elsewhere", "up", "-d")]
    [TestCase("--workdir", "/", "up", "-d")]
    [TestCase("--workdir=/", "up", "-d")]
    [TestCase("--no-such-option", "up", "-d")]
    public void AFileOrAFolderOfTheCallers_StopsTheDoor(params string[] arguments)
    {
        var run = _clone.RunScript(Script, arguments);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero.And.Not.EqualTo(ComposesExit));
            Assert.That(_clone.DockerArgs, Is.Empty, "compose never ran");
            Assert.That(run.Said, Does.Contain($"'{arguments[0]}'"));
        });
    }

    /// <summary>
    /// An option of run or exec the door doesn't know, a bind mount, a host file read into the environment, another
    /// user or entrypoint among them, and a copy into a container stop the door before compose runs.
    /// </summary>
    [TestCase("run", "-v", "/outside:/x", "acp-server")]
    [TestCase("run", "--volume=/outside:/x", "acp-server")]
    [TestCase("run", "--env-from-file", "/outside/.env", "acp-server")]
    [TestCase("run", "-u", "0", "acp-server")]
    [TestCase("run", "--entrypoint", "sh", "acp-server")]
    [TestCase("exec", "-u", "0", "api", "sh")]
    [TestCase("exec", "--privileged", "api", "sh")]
    [TestCase("cp", "/outside/key.pem", "api:/tmp/key.pem")]
    [TestCase("config", "-o", "/repositories/leak.yml")]
    [TestCase("config", "--output=/repositories/leak.yml")]
    [TestCase("config", "--environment")]
    [TestCase("export", "-o", "/repositories/api.tar", "api")]
    [TestCase("publish", "registry/stack")]
    [TestCase("bridge", "convert")]
    [TestCase("build", "--ssh", "default")]
    [TestCase("up", "--watch")]
    [TestCase("up", "-w")]
    [TestCase("create", "api")]
    public void AnOptionThatReachesTheHost_StopsTheDoor(params string[] arguments)
    {
        string[] neverRun = ["cp", "export", "publish", "bridge", "create"];
        string refused = neverRun.Contains(arguments[0]) ? arguments[0] : arguments[1].Split('=')[0];

        var run = _clone.RunScript(Script, arguments);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero.And.Not.EqualTo(ComposesExit));
            Assert.That(_clone.DockerArgs, Is.Empty, "compose never ran");
            Assert.That(run.Said, Does.Contain($"'{refused}"));
        });
    }

    /// <summary>
    /// The options the door knows still reach compose as given, and what follows a run's or an exec's service is the
    /// container's own command, never read as the door's.
    /// </summary>
    [TestCase("run", "--rm", "-T", "acp-server")]
    [TestCase("run", "--rm", "-i", "--no-deps", "-e", "A=1", "--env=B=2", "-w", "/workspace", "agent")]
    [TestCase("run", "--rm", "agent", "ls", "-v", "-u", "/x")]
    [TestCase("exec", "-T", "api", "dotnet", "--info")]
    [TestCase("up", "-d", "--build", "api")]
    [TestCase("logs", "-f", "api")]
    [TestCase("-p", "other", "ps")]
    [TestCase("--profile", "ollama", "up", "-d", "ollama")]
    [TestCase("logs", "-t", "--tail", "50", "api")]
    [TestCase("down", "-v", "--remove-orphans")]
    [TestCase("build", "--no-cache", "acp-server")]
    public void TheOptionsTheDoorKnows_ReachCompose(params string[] arguments)
    {
        var run = _clone.RunScript(Script, arguments);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ComposesExit), run.Error);
            Assert.That(_clone.DockerArgs.Skip(5), Is.EqualTo(arguments));
        });
    }

    /// <summary>
    /// Config reaches compose with its env files left unread, so what it prints, or writes, never holds a secret's
    /// value.
    /// </summary>
    [Test]
    public void Config_LeavesTheEnvFilesUnread()
    {
        var run = _clone.RunScript(Script, "config", "--quiet");

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ComposesExit), run.Error);
            Assert.That(_clone.DockerArgs.Skip(5), Is.EqualTo(new[] { "config", "--quiet", "--no-env-resolution" }));
        });
    }
}
