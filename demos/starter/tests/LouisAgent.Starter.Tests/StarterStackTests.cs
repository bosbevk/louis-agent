using LouisAgent.Testing.Containers;
using LouisAgent.Testing.Settings;
using Microsoft.Extensions.Configuration;

namespace LouisAgent.Starter.Tests;

/// <summary>
/// The starter's stack: its API, SQL Server for the accounts and MongoDB for the chats. Only the API is reached, from
/// this PC alone; the keys behind every sign-in are in a volume no other service mounts, and what lasts is in volumes.
/// </summary>
/// <remarks>Plain string checks on the files' lines, no regex (ADR 0057).</remarks>
public class StarterStackTests
{
    /// <summary>The starter's stack, from the repository's root.</summary>
    private const string Docker = "demos/starter/docker";

    /// <summary>The starter's program.</summary>
    private static readonly string Program =
        Path.Combine(TestPaths.RepoRoot, "demos/starter/hosts/LouisAgent.Starter.Api");

    /// <summary>The starter's compose file.</summary>
    private static readonly string Compose = Path.Combine(TestPaths.RepoRoot, Docker, "docker-compose.yml");

    /// <summary>What the program reads in its container.</summary>
    private static readonly IConfiguration InItsContainer = new ConfigurationBuilder()
        .AddJsonFile(Path.Combine(Program, "appsettings.json"))
        .AddJsonFile(Path.Combine(Program, "appsettings.Docker.json"), optional: true)
        .Build();

    /// <summary>
    /// The keys behind every sign-in stand in a named volume only the API mounts, where its settings say; the image
    /// makes the folder root's alone, so the empty volume mounted over it takes that owner and that mode.
    /// </summary>
    [Test]
    public void TheSignInKeys_AreMountedInTheApiAlone()
    {
        var mounted = Mounts().Where(found =>
            found.Mount.Source == "sign-in-keys" || found.Mount.Target.StartsWith("/sign-in-keys"));

        Assert.Multiple(() =>
        {
            Assert.That(mounted, Is.EqualTo(new[] { ("api", ("sign-in-keys", "/sign-in-keys")) }));
            Assert.That(InItsContainer["Accounts:SignInKeysDirectory"], Is.EqualTo("/sign-in-keys"));
            Assert.That(Lines("Dockerfile"),
                Does.Contain("RUN mkdir -p /sign-in-keys && chmod 700 /sign-in-keys"));
            Assert.That(DeclaredVolumes(), Does.Contain("sign-in-keys:"));
        });
    }

    /// <summary>
    /// The three services and what each keeps: every one but the logs in a volume the stack declares, and no folder
    /// mounted beneath another of the same service.
    /// </summary>
    [Test]
    public void EachService_KeepsWhatLasts_InAVolumeOfItsOwn()
    {
        (string, (string, string))[] expected =
        [
            ("api", ("sign-in-keys", "/sign-in-keys")), ("api", ("audit", "/audit")), ("api", ("../logs", "/logs")),
            ("sql", ("accounts", "/var/opt/mssql")), ("mongo", ("chats", "/data/db"))
        ];
        var volumes = expected.Select(found => found.Item2.Item1).Where(source => !source.StartsWith('.'));

        Assert.Multiple(() =>
        {
            Assert.That(Mounts(), Is.EqualTo(expected));
            Assert.That(volumes.Except(DeclaredVolumes().Select(line => line.TrimEnd(':'))), Is.Empty);
        });
    }

    /// <summary>Only the API has a port on this machine, on 127.0.0.1 alone; the databases have none.</summary>
    [Test]
    public void OnlyTheApi_IsReached_FromThisMachineAlone()
    {
        var ports = Lines("docker-compose.yml").Where(line => line.StartsWith("- \"") && line.EndsWith("\""));

        Assert.That(ports, Is.EqualTo(new[] { "- \"127.0.0.1:${STARTER_PORT:-5102}:8080\"" }));
    }

    /// <summary>The databases are the images CI's tests run on, so what is tested is what the stack runs.</summary>
    [TestCase("image: mongo:7.0")]
    [TestCase("image: mcr.microsoft.com/mssql/server:2025-latest")]
    public void TheDatabases_AreTheImagesCiTestsOn(string image)
    {
        var tested = File.ReadAllLines(Path.Combine(TestPaths.RepoRoot, ".github/workflows/ci.yml"))
            .Select(line => line.Trim());

        Assert.That(Lines("docker-compose.yml"), Does.Contain(image));
        Assert.That(tested, Does.Contain(image));
    }

    /// <summary>
    /// Each service reads its own secrets file, in the folder up.ps1 hands compose, and stops without it; no
    /// password stands in the compose file.
    /// </summary>
    [TestCase("secrets.api.env")]
    [TestCase("secrets.sql.env")]
    [TestCase("secrets.mongo.env")]
    public void EachService_ReadsItsOwnSecretsFile(string file)
    {
        string[] compose = Lines("docker-compose.yml");
        const string started = "start the starter with pwsh demos/starter/docker/up.ps1";
        const string folder = $"${{STARTER_STACK_SECRETS_FOLDER:?{started}}}";
        int at = Array.IndexOf(compose, $"- path: {folder}/{file}");

        Assert.That(at, Is.GreaterThanOrEqualTo(0));
        Assert.That(compose[at + 1], Is.EqualTo("required: true"));
    }

    /// <summary>
    /// In its container the program keeps its chats in MongoDB and its audit record in its volume, and starts whatever
    /// the agent starts as a user the image makes.
    /// </summary>
    [TestCase("Api:Sessions:Store", "mongo")]
    [TestCase("Agent:AuditDirectory", "/audit")]
    [TestCase("Agent:LogDirectory", "/logs")]
    [TestCase("Agent:Scripts:RunAs", "skill-runner")]
    public void InItsContainer_TheProgramKeepsWhatLasts(string key, string value) =>
        Assert.That(InItsContainer[key], Is.EqualTo(value));

    /// <summary>The image publishes the starter's program, makes the runner a user of its own, and starts it.</summary>
    [TestCase("RUN dotnet publish \"demos/starter/hosts/LouisAgent.Starter.Api/LouisAgent.Starter.Api.csproj\" "
              + "-c Release -o /app/publish")]
    [TestCase("RUN useradd --uid 10001 --create-home --shell /usr/sbin/nologin skill-runner")]
    [TestCase("ENTRYPOINT [\"dotnet\", \"LouisAgent.Starter.Api.dll\"]")]
    public void TheImage_CarriesTheStarter(string line) =>
        Assert.That(Lines("Dockerfile"), Does.Contain(line));

    /// <summary>The API's service sets only settings its appsettings.json names, under their keys.</summary>
    [Test]
    public void ItsService_SetsOnlyTheSettingsTheFileNames()
    {
        var given = File.Exists(Compose) ? ContainerSettings.OfComposeService(Compose, "api") : [];

        Assert.That(given, Is.Not.Empty, "the service's environment block was read");
        Assert.That(UnknownSettings.Among(Program, given), Is.Empty);
    }

    /// <summary>Every mount of the stack, with its service, in the file's order; none while there is no file.</summary>
    private static IReadOnlyList<(string Service, (string Source, string Target) Mount)> Mounts() =>
        File.Exists(Compose)
            ? [
                .. ComposeMounts.Services(Compose)
                    .SelectMany(service => ComposeMounts.Of(Compose, service), (service, mount) => (service, mount))
            ]
            : [];

    /// <summary>The volumes the stack declares, the file's last block of them.</summary>
    private static IEnumerable<string> DeclaredVolumes()
    {
        string[] compose = Lines("docker-compose.yml");
        return compose.Skip(Array.LastIndexOf(compose, "volumes:") + 1).Where(line => !line.StartsWith('#'));
    }

    /// <summary>A file of the stack, each line trimmed; none while there is no file.</summary>
    private static string[] Lines(string file)
    {
        string path = Path.Combine(TestPaths.RepoRoot, Docker, file);
        return File.Exists(path) ? [.. File.ReadAllLines(path).Select(line => line.Trim())] : [];
    }
}
