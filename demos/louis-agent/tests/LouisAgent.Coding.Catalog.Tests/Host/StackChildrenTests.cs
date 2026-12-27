using System.Text.Json;
using LouisAgent.Testing.Containers;
using Microsoft.Extensions.Configuration;

namespace LouisAgent.Coding.Tests.Host;

/// <summary>
/// In the stack and the orchestrator, whatever the agent starts runs as skill-runner, made from the person's ids: each
/// image has that user with a home and trusts the git trees it works on, each program names it, and each service that
/// mounts the repository covers the folders that hold the secrets, so a child finds them empty.
/// </summary>
/// <remarks>Plain string checks on the files' lines, no regex (ADR 0057).</remarks>
public class StackChildrenTests
{
    /// <summary>The user the agent's children run as.</summary>
    private const string Runner = "skill-runner";

    /// <summary>The coding stack's compose file, from the repository's root.</summary>
    private const string Compose = "demos/louis-agent/docker/docker-compose.yml";

    /// <summary>The runner's uid and gid when the person sets none, clear of any user the base image has.</summary>
    private const int DefaultId = 10001;

    /// <summary>The start of each line that tells git a tree is to be trusted for every user.</summary>
    private const string Trust = "git config --system --add safe.directory";

    /// <summary>The line that stops a build whose git can't read a trust line ending in /*.</summary>
    private const string GitAtLeast = "RUN dpkg --compare-versions \"$(git --version | cut -d' ' -f3)\" ge 2.46";

    /// <summary>The venv the runner's scripts install into, in its own home.</summary>
    private const string RunnersVenv = "/home/skill-runner/python-venv";

    /// <summary>A file's lines, each trimmed.</summary>
    private static string[] Lines(string path) =>
        File.ReadAllLines(Path.Combine(TestPaths.RepoRoot, path)).Select(line => line.Trim()).ToArray();

    /// <summary>
    /// Each image makes the runner with a home, where git, dotnet and Python keep their files, and trusts the
    /// repository and the mounted repositories, which root's files are to git.
    /// </summary>
    [TestCase("api")]
    [TestCase("mcp-server")]
    [TestCase("acp-server")]
    [TestCase("agent")]
    public void EachImage_MakesTheRunnerAHome_AndTrustsTheTrees(string image)
    {
        var lines = Lines($"demos/louis-agent/docker/images/Dockerfile.{image}");
        string trustsTheTrees = $"RUN {Trust} /workspace && {Trust} '/repositories/*'";

        Assert.Multiple(() =>
        {
            AssertMakesTheRunner(lines);
            Assert.That(lines, Does.Contain(trustsTheTrees));
        });
    }

    /// <summary>
    /// Each image stops its build when its git is older than 2.46, the first that reads the trust line's
    /// <c>/repositories/*</c> as every repository under it, so a base image that moved back fails the build, not git.
    /// </summary>
    [TestCase("api")]
    [TestCase("mcp-server")]
    [TestCase("acp-server")]
    [TestCase("agent")]
    public void EachImage_RefusesAGitTooOldForItsTrustLine(string image)
    {
        var lines = Lines($"demos/louis-agent/docker/images/Dockerfile.{image}");

        Assert.That(lines, Does.Contain(GitAtLeast));
    }

    /// <summary>
    /// The orchestrator's image makes the same runner, trusts only the service it watches, mounted at /service, and
    /// gives the runner a folder of its own for the replay's errors, never the state folder root writes in.
    /// </summary>
    [Test]
    public void TheOrchestratorsImage_MakesTheRunner_TrustsOnlyTheService_AndGivesItOnlyTheReplayFolder()
    {
        var lines = Lines("demos/louis-agent/docker/images/Dockerfile.orchestrator");

        Assert.Multiple(() =>
        {
            AssertMakesTheRunner(lines);
            Assert.That(lines, Does.Contain($"RUN {Trust} /service"));
            Assert.That(lines, Has.None.Contains($"{Trust} '*'"), "git's check stays on for every other tree");
            Assert.That(lines, Does.Contain($"RUN mkdir -p /replay && chown {Runner}: /replay"));
            Assert.That(lines.Where(line => line.Contains("chown")), Has.None.Contains("/state"),
                "root writes its records in /state, so the runner owns no part of it");
            Assert.That(lines, Does.Contain("ENV DOTNET_ENVIRONMENT=Docker"), "no compose file sets it");
        });
    }

    /// <summary>In its container the orchestrator runs git and dotnet as the runner, in the folders mounted.</summary>
    [Test]
    public void TheOrchestrator_RunsItsChildrenAsTheRunner_InTheMountedFolders()
    {
        var settings = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(TestPaths.RepoRoot,
                "demos/louis-agent/hosts/LouisAgent.Orchestrator/appsettings.Docker.json"))
            .Build();

        Assert.Multiple(() =>
        {
            Assert.That(settings["Agent:Scripts:RunAs"], Is.EqualTo(Runner));
            Assert.That(settings["Orchestrator:ServiceRoot"], Is.EqualTo("/service"));
            Assert.That(settings["Orchestrator:StateDirectory"], Is.EqualTo("/state"));
            Assert.That(settings["Orchestrator:ReplayErrorsDirectory"], Is.EqualTo("/replay"));
        });
    }

    /// <summary>
    /// An image makes the runner from the person's ids, defaulting to ones no base-image user has: whoever holds the
    /// uid gives it up, and root is refused.
    /// </summary>
    private static void AssertMakesTheRunner(string[] lines)
    {
        const string makesTheRunner =
            "&& useradd --uid \"$RUNNER_UID\" --gid \"$RUNNER_GID\" --create-home --shell /usr/sbin/nologin";
        const string freesTheUid =
            "&& if taken=$(getent passwd \"$RUNNER_UID\"); then userdel --remove \"${taken%%:*}\"; fi \\";
        const string neverRoot = "RUN test \"$RUNNER_UID\" -ne 0 && test \"$RUNNER_GID\" -ne 0 \\";

        Assert.That(lines, Does.Contain($"ARG RUNNER_UID={DefaultId}").And.Contain($"ARG RUNNER_GID={DefaultId}"));
        Assert.That(lines, Does.Contain(neverRoot).And.Contain(freesTheUid));
        Assert.That(lines, Does.Contain($"{makesTheRunner} {Runner}"));
    }

    /// <summary>
    /// Compose builds each image with the person's ids from its .env, so on a Linux host the runner owns what they
    /// own; with none set, the image's own default.
    /// </summary>
    [TestCase("api")]
    [TestCase("mcp-server")]
    [TestCase("acp-server")]
    [TestCase("agent")]
    public void EachImage_IsBuiltWithThePersonsIds(string image)
    {
        var compose = Lines("demos/louis-agent/docker/docker-compose.yml");
        int built = Array.IndexOf(compose, $"dockerfile: demos/louis-agent/docker/images/Dockerfile.{image}");
        var buildBlock = compose.Skip(built + 1).TakeWhile(line => line == "args:" || line.StartsWith("RUNNER_"));

        Assert.That(buildBlock,
            Is.EqualTo(new[]
            {
                "args:", $"RUNNER_UID: ${{RUNNER_UID:-{DefaultId}}}", $"RUNNER_GID: ${{RUNNER_GID:-{DefaultId}}}"
            }));
    }

    /// <summary>Each program in the stack starts the agent's children as the runner, into a venv it owns.</summary>
    [TestCase("LouisAgent.CodingApi")]
    [TestCase("LouisAgent.CodingMcp")]
    [TestCase("LouisAgent.CodingAcp")]
    [TestCase("LouisAgent.CodingCli")]
    public void EachProgram_RunsTheAgentsChildrenAsTheRunner(string program)
    {
        var settings = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(TestPaths.RepoRoot, "demos/louis-agent/hosts", program,
                "appsettings.Docker.json"))
            .Build();

        Assert.Multiple(() =>
        {
            Assert.That(settings["Agent:Scripts:RunAs"], Is.EqualTo(Runner));
            Assert.That(settings["Agent:Scripts:PythonVenv"], Is.EqualTo(RunnersVenv));
        });
    }

    /// <summary>
    /// No script, compose file, template or doc sends anyone to a secrets file in a config folder, where the settings
    /// scripts no longer write one and delete what they wrote; the fixes' records, which tell what was, aside.
    /// </summary>
    [Test]
    public void NothingNamesASecretsFileInConfig()
    {
        var naming = FilesOfKinds(".sh", ".ps1", ".yml", ".example", ".md")
            .Where(file => File.ReadAllText(Path.Combine(TestPaths.RepoRoot, file)).Contains("config/secrets"));

        Assert.That(naming, Is.Empty);
    }

    /// <summary>
    /// Nothing that runs starts a stack's compose but its up.ps1, which checks where the secrets are first: no line of
    /// a script, example or page hands docker compose a stack's file, and no template hands it to docker at all.
    /// </summary>
    [Test]
    public void NothingStartsAStacksCompose_ButItsUpScript()
    {
        string[] composeFiles =
        [
            "louis-agent/docker/docker-compose.yml", "site/docker/docker-compose.yml",
            "starter/docker/docker-compose.yml"
        ];
        var starting = FilesOfKinds(RunningKinds).Where(file =>
        {
            string text = ReadWithSlashes(file);
            if (Path.GetExtension(file) == ".json") return composeFiles.Any(text.Contains);
            return text.Split('\n').Any(line => line.Contains("compose -f") && composeFiles.Any(line.Contains));
        });

        Assert.That(starting, Is.Empty);
    }

    /// <summary>
    /// Nothing that runs sends anyone to the folders the secrets lived in inside the repository, now that each stack's
    /// secrets live in a folder outside it; the ignore files, which keep an old file out of git and the build, aside.
    /// </summary>
    [Test]
    public void NothingNamesTheOldSecretsFolders()
    {
        string[] oldFolders = ["louis-agent/secrets", "site/secrets", "secrets/secrets."];
        var naming = FilesOfKinds(RunningKinds)
            .Where(file => oldFolders.Any(ReadWithSlashes(file).Contains));

        Assert.That(naming, Is.Empty);
    }

    /// <summary>Each of Rider's templates is JSON Rider can read, so a copy of one loads as it is.</summary>
    [TestCase("rider-acp.example.json")]
    [TestCase("rider-mcp-servers.example.json")]
    public void EachRiderTemplate_IsJson(string template)
    {
        string path = Path.Combine(TestPaths.RepoRoot, "demos/louis-agent/config/rider", template);

        Assert.DoesNotThrow(() => JsonDocument.Parse(File.ReadAllText(path)).Dispose());
    }

    /// <summary>The kinds of file that run or are run from: scripts, templates, examples and the pages' code.</summary>
    private static readonly string[] RunningKinds = [".sh", ".ps1", ".json", ".example", ".cs"];

    /// <summary>
    /// The repository's files of these kinds under src, demos and packs, as paths from its root: build output, the
    /// tests, which read these files on purpose, recorded answers, the runs a site publishes, runs' data and the
    /// fixes' records, which tell what was, aside.
    /// </summary>
    private static IEnumerable<string> FilesOfKinds(params string[] kinds)
    {
        string[] records = ["src/docs/fixes/", "src/docs/learning/", "src/docs/plans/"];
        string[] skipped =
            ["/bin/", "/obj/", "/node_modules/", "/tests/", "/recordings/evals/", "/wwwroot/evals/", "/data/"];
        string[] roots = ["src", "demos", "packs"];
        return roots
            .SelectMany(root => Directory.EnumerateFiles(Path.Combine(TestPaths.RepoRoot, root), "*",
                SearchOption.AllDirectories))
            .Select(file => Path.GetRelativePath(TestPaths.RepoRoot, file).Replace('\\', '/'))
            .Where(file => kinds.Contains(Path.GetExtension(file)))
            .Where(file => !skipped.Any(file.Contains) && !records.Any(file.StartsWith));
    }

    /// <summary>A file's text with Windows' path separators, doubled in JSON too, read as forward slashes.</summary>
    private static string ReadWithSlashes(string file) =>
        File.ReadAllText(Path.Combine(TestPaths.RepoRoot, file)).Replace("\\\\", "/").Replace('\\', '/');

    /// <summary>
    /// No service lays anything over a folder of the repository to hide secrets: the secrets live outside every
    /// repository, and up.ps1 refuses to start while a file named like one lies where the agent can read it.
    /// </summary>
    [Test]
    public void NoServiceHidesAFolderOfTheRepository()
    {
        var compose = Lines("demos/louis-agent/docker/docker-compose.yml");

        Assert.Multiple(() =>
        {
            Assert.That(compose.Count(line => line == "- ../../../:/workspace"), Is.EqualTo(4),
                "the services that mount the repository");
            Assert.That(compose.Where(line => line.StartsWith("target: /workspace")), Is.Empty);
            Assert.That(compose, Has.None.EqualTo("- type: tmpfs"));
        });
    }

    /// <summary>
    /// Each service that writes its logs to the host mounts the audit volume at /audit, a place of its own beside the
    /// logs and never under them, so no rename in the logs folder the runner can write moves the record; the volume is
    /// root's, and neither a child nor the agent's file tools reach it.
    /// </summary>
    [TestCase("mcp-server")]
    [TestCase("acp-server")]
    [TestCase("api")]
    [TestCase("local-agent")]
    public void EachServiceWritingLogs_MountsTheAuditVolumeInAPlaceOfItsOwn(string service)
    {
        var mounts = ComposeMounts.Of(Path.Combine(TestPaths.RepoRoot, Compose), service);

        Assert.Multiple(() =>
        {
            Assert.That(mounts, Does.Contain(("../logs", "/logs")));
            Assert.That(mounts, Does.Contain(("audit", "/audit")));
            Assert.That(mounts.Select(mount => mount.Target), Does.Not.Contain("/logs/audit"));
        });
    }

    /// <summary>The audit volume is one the stack declares, so every service shares one chain.</summary>
    [Test]
    public void TheAuditVolume_IsDeclaredByTheStack()
    {
        var compose = Lines(Compose);
        // The file's own volumes are its last block of them, after every service's.
        int volumes = Array.LastIndexOf(compose, "volumes:");

        Assert.That(compose.Skip(volumes).Where(line => !line.StartsWith('#')).TakeWhile(line => line != "networks:"),
            Does.Contain("audit:"));
    }

    /// <summary>
    /// The keys behind every sign-in stand in a named volume only the API mounts, where the API's settings say and
    /// beneath no other folder of the stack's; the image makes the folder root's alone, so the empty volume mounted
    /// over it takes that owner and that mode.
    /// </summary>
    [Test]
    public void TheSignInKeys_AreMountedInTheApiAlone()
    {
        string compose = Path.Combine(TestPaths.RepoRoot, Compose);
        var settings = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(TestPaths.RepoRoot, "demos/louis-agent/hosts/LouisAgent.CodingApi",
                "appsettings.Docker.json"))
            .Build();
        var mounted = ComposeMounts.Services(compose)
            .SelectMany(service => ComposeMounts.Of(compose, service), (service, mount) => (service, mount))
            .Where(found => found.mount.Source == "sign-in-keys" || found.mount.Target.StartsWith("/sign-in-keys"));

        Assert.Multiple(() =>
        {
            Assert.That(mounted, Is.EqualTo(new[] { ("api", ("sign-in-keys", "/sign-in-keys")) }));
            Assert.That(settings["Accounts:SignInKeysDirectory"], Is.EqualTo("/sign-in-keys"));
            Assert.That(Lines("demos/louis-agent/docker/images/Dockerfile.api"),
                Does.Contain("RUN mkdir -p /sign-in-keys && chmod 700 /sign-in-keys"));
            Assert.That(Lines(Compose).Skip(Array.LastIndexOf(Lines(Compose), "volumes:")),
                Does.Contain("sign-in-keys:"), "a volume the stack declares");
        });
    }

    /// <summary>
    /// No service mounts one folder beneath another it mounts, so a rename in the outer folder can never move where the
    /// inner one is mounted when the container next starts.
    /// </summary>
    [Test]
    public void NoService_MountsOneFolderBeneathAnother()
    {
        string compose = Path.Combine(TestPaths.RepoRoot, Compose);

        var nested = ComposeMounts.Services(compose).SelectMany(service => Nested(compose, service));

        Assert.That(nested, Is.Empty);
    }

    /// <summary>Each of the service's mounts that lands beneath another of its mounts.</summary>
    private static IEnumerable<string> Nested(string compose, string service)
    {
        var targets = ComposeMounts.Of(compose, service).Select(mount => mount.Target).ToList();
        return
            from inner in targets
            from outer in targets
            where inner.StartsWith($"{outer.TrimEnd('/')}/", StringComparison.Ordinal)
            select $"{service}: {inner} under {outer}";
    }
}
