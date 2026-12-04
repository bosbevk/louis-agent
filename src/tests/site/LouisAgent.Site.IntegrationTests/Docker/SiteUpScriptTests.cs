using LouisAgent.Testing.Secrets;

namespace LouisAgent.Site.IntegrationTests.Docker;

/// <summary>
/// The sites' up.ps1 is the one way a repository workflow runs their compose. It hands compose the checked secrets
/// folder, and while a file named like a secret lies in this repository it names each one and lets only commands
/// that start nothing through. What compose prints, and how it ends, pass through untouched.
/// </summary>
[Category("Integration")]
public class SiteUpScriptTests
{
    private const string Script = "src/site/docker/up.ps1";

    private const string Module = "src/tools/StackSecrets/StackSecrets.psm1";

    private const string EnvFile = "src/site/config/.env";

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
        _folder = Path.Combine(_clone.Elsewhere, "site-secrets");
        _clone.WriteLines(EnvFile, $"SITE_SECRETS_FOLDER={_folder}");
        _clone.FakeDocker(ComposesExit);
    }

    /// <summary>Removes the clone.</summary>
    [TearDown]
    public void TearDown() => _clone.Dispose();

    /// <summary>
    /// With nothing found, compose gets the sites' file and .env by their full paths, then the arguments as given,
    /// with the checked folder over the one the shell held; what it prints is all stdout holds, and its exit code is
    /// the script's.
    /// </summary>
    [Test]
    public void WithNothingFound_ComposeRuns_AsGiven_WithTheCheckedFolder()
    {
        _clone.Inherited["SITE_STACK_SECRETS_FOLDER"] = _clone.InClone("src/site/secrets");

        var run = _clone.RunScript(Script, "up", "-d", "--build");

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ComposesExit), run.Error);
            Assert.That(run.Output, Is.EqualTo($"compose says hello{Environment.NewLine}"), "nothing of its own");
            Assert.That(_clone.DockerArgs, Is.EqualTo(new[]
            {
                "compose", "-f", _clone.InClone("src/site/docker/docker-compose.yml"), "--env-file",
                _clone.InClone(EnvFile), "up", "-d", "--build"
            }));
            Assert.That(_clone.DockerFolders, Is.EqualTo($"|{_folder}"));
        });
    }

    /// <summary>An old secrets file in this repository is named, and stops a start; a stop still runs.</summary>
    [Test]
    public void AnOldSecretsFileHere_StopsAStart_ButNotAStop()
    {
        _clone.WriteLines("src/site/secrets/secrets.site.env", "KEY=planted-value");
        string file = _clone.InClone("src/site/secrets/secrets.site.env");

        var start = _clone.RunScript(Script, "up", "-d");
        string[] startArgs = _clone.DockerArgs;
        var stop = _clone.RunScript(Script, "down");

        Assert.Multiple(() =>
        {
            Assert.That(start.ExitCode, Is.Not.Zero);
            Assert.That(start.Said, Does.Contain(file).And.Not.Contain("planted-value"));
            Assert.That(startArgs, Is.Empty, "compose never started");
            Assert.That(stop.ExitCode, Is.EqualTo(ComposesExit), stop.Error);
        });
    }

    /// <summary>A folder that isn't safe stops every command, since compose would read the files from it.</summary>
    [Test]
    public void AFolderInThisRepository_StopsEveryCommand()
    {
        _clone.WriteLines(EnvFile, $"SITE_SECRETS_FOLDER={_clone.InClone("site-secrets")}");

        var run = _clone.RunScript(Script, "ps");

        Assert.Multiple(() =>
        {
            Assert.That(run.Said, Does.Contain("SITE_SECRETS_FOLDER"));
            Assert.That(_clone.DockerArgs, Is.Empty);
        });
    }

    /// <summary>
    /// A secret found in this repository stops a build too, whatever its name's case, since the build sends this
    /// repository to Docker and Docker's ignore rules match case exactly; a stack's config/.env in another case is
    /// no stack's own.
    /// </summary>
    [TestCase("src/site/secrets/secrets.site.env")]
    [TestCase("src/x/.ENV")]
    [TestCase("src/x/config/.ENV")]
    public void ASecretHere_StopsABuild(string path)
    {
        _clone.WriteLines(path, "KEY=planted-value");

        var run = _clone.RunScript(Script, "build");

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(run.Said, Does.Contain("build"));
            Assert.That(_clone.DockerArgs, Is.Empty, "compose never ran");
        });
    }

    /// <summary>
    /// A compose file, an env file or a project folder of the caller's, a bind mount on a run and a copy into a
    /// container stop the door before compose runs, since each reaches a host folder the door never checked.
    /// </summary>
    [TestCase("-f", "override.yml", "up", "-d")]
    [TestCase("--env-file=other.env", "up", "-d")]
    [TestCase("--project-directory", "/elsewhere", "up", "-d")]
    [TestCase("run", "-v", "/outside:/x", "site")]
    [TestCase("cp", "/outside/key.pem", "site:/tmp/key.pem")]
    public void AWayToAHostFolder_StopsTheDoor(params string[] arguments)
    {
        var run = _clone.RunScript(Script, arguments);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero.And.Not.EqualTo(ComposesExit));
            Assert.That(_clone.DockerArgs, Is.Empty, "compose never ran");
            Assert.That(run.Said, Does.Contain($"'{arguments[0]}'"));
        });
    }
}
