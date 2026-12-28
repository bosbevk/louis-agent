using LouisAgent.Testing.Secrets;

namespace LouisAgent.Starter.IntegrationTests.Docker;

/// <summary>
/// The starter's up.ps1 is the one way its compose is run. It hands compose the checked secrets folder, and while a
/// file named like a secret lies in this repository it names each one and lets only commands that start nothing
/// through. What compose prints, and how it ends, pass through untouched.
/// </summary>
[Category("Integration")]
public class StarterUpScriptTests
{
    private const string Script = "demos/starter/docker/up.ps1";

    private const string Module = "src/tools/StackSecrets";

    private const string EnvFile = "demos/starter/config/.env";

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
        _folder = Path.Combine(_clone.Elsewhere, "starter-secrets");
        _clone.WriteLines(EnvFile, $"STARTER_SECRETS_FOLDER={_folder}", "STARTER_PORT=5199");
        _clone.FakeDocker(ComposesExit);
    }

    /// <summary>Removes the clone.</summary>
    [TearDown]
    public void TearDown() => _clone.Dispose();

    /// <summary>
    /// With nothing found, compose gets the starter's file and .env by their full paths, then the arguments as given,
    /// with the checked folder over the one the shell held; what it prints is all stdout holds, and its exit code is
    /// the script's.
    /// </summary>
    [Test]
    public void WithNothingFound_ComposeRuns_AsGiven_WithTheCheckedFolder()
    {
        _clone.Inherited["STARTER_STACK_SECRETS_FOLDER"] = _clone.InClone("demos/starter/secrets");

        var run = _clone.RunScript(Script, "up", "-d", "--build");

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ComposesExit), run.Error);
            Assert.That(run.Output, Is.EqualTo($"compose says hello{Environment.NewLine}"), "nothing of its own");
            Assert.That(_clone.DockerArgs, Is.EqualTo(new[]
            {
                "compose", "-f", _clone.InClone("demos/starter/docker/docker-compose.yml"), "--env-file",
                _clone.InClone(EnvFile), "up", "-d", "--build"
            }));
            Assert.That(_clone.DockerStarterFolder, Is.EqualTo(_folder));
        });
    }

    /// <summary>A file named like a secret in this repository is named, and stops a start; a stop still runs.</summary>
    [Test]
    public void ASecretHere_StopsAStart_ButNotAStop()
    {
        _clone.WriteLines("demos/starter/secrets.api.env", "KEY=planted-value");
        string file = _clone.InClone("demos/starter/secrets.api.env");

        var start = _clone.RunScript(Script, "up", "-d");
        string[] startArgs = _clone.DockerArgs;
        var stop = _clone.RunScript(Script, "down");

        Assert.Multiple(() =>
        {
            Assert.That(start.ExitCode, Is.Not.Zero.And.Not.EqualTo(ComposesExit));
            Assert.That(start.Said, Does.Contain(file).And.Not.Contain("planted-value"));
            Assert.That(startArgs, Is.Empty, "compose never started");
            Assert.That(stop.ExitCode, Is.EqualTo(ComposesExit), stop.Error);
        });
    }

    /// <summary>A folder that isn't safe stops every command, since compose would read the files from it.</summary>
    [Test]
    public void AFolderInThisRepository_StopsEveryCommand()
    {
        _clone.WriteLines(EnvFile, $"STARTER_SECRETS_FOLDER={_clone.InClone("starter-secrets")}");

        var run = _clone.RunScript(Script, "ps");

        Assert.Multiple(() =>
        {
            Assert.That(run.Said, Does.Contain("STARTER_SECRETS_FOLDER"));
            Assert.That(_clone.DockerArgs, Is.Empty);
        });
    }

    /// <summary>
    /// A name compose doesn't read, or the folder only the door hands it, stops the door, its value never shown.
    /// </summary>
    [TestCase("ACCOUNTS_PASSWORD")]
    [TestCase("STARTER_STACK_SECRETS_FOLDER")]
    public void ANameComposeDoesntRead_InTheEnv_StopsTheDoor(string name)
    {
        _clone.WriteLines(EnvFile, $"STARTER_SECRETS_FOLDER={_folder}", $"{name}=hidden-value");

        var run = _clone.RunScript(Script, "ps");

        Assert.Multiple(() =>
        {
            Assert.That(run.Said, Does.Contain(name).And.Not.Contain("hidden-value"));
            Assert.That(_clone.DockerArgs, Is.Empty);
        });
    }
}
