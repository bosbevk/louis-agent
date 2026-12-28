using System.Text.Json;
using LouisAgent.Abstractions.Tenancy;
using LouisAgent.Choices;
using LouisAgent.CodingAcp;
using LouisAgent.CodingApi;
using LouisAgent.CodingCli;
using LouisAgent.CodingMcp;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Identities.Coding;
using LouisAgent.Testing.Containers;
using LouisAgent.Testing.Secrets;
using LouisAgent.Testing.Settings;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace LouisAgent.Coding.Tests.Host;

/// <summary>
/// Each coding program's appsettings.json names every setting its host can be given, each at its default, from what
/// its composition binds. Golden files: <c>LOUIS_UPDATE_GOLDEN=1</c> writes them again, and their diff is the review.
/// </summary>
public class CodingAppSettingsTests
{
    /// <summary>The coding API's file, from its web host's composition.</summary>
    [Test]
    public void TheApisAppSettings_HoldEverySettingAtItsDefault() =>
        AssertMatches("LouisAgent.CodingApi", WebApplication.CreateBuilder(), CodingApiComposition.Compose);

    /// <summary>The terminal's file, from its console host's composition.</summary>
    [Test]
    public void TheCliAppSettings_HoldEverySettingAtItsDefault() =>
        AssertMatches("LouisAgent.CodingCli", ConsoleBuilder(), CodingCliComposition.Compose);

    /// <summary>Rider's file, from its console host's composition.</summary>
    [Test]
    public void TheAcpAppSettings_HoldEverySettingAtItsDefault() =>
        AssertMatches("LouisAgent.CodingAcp", ConsoleBuilder(), CodingAcpComposition.Compose);

    /// <summary>The MCP server's file, from the console host stdio runs on.</summary>
    [Test]
    public void TheMcpAppSettings_HoldEverySettingAtItsDefault() =>
        AssertMatches("LouisAgent.CodingMcp", ConsoleBuilder(), CodingMcpComposition.Compose);

    /// <summary>
    /// The coding API is one product for the operator, its own agent's, reached on this machine: its evals call it at
    /// 127.0.0.1.
    /// </summary>
    [Test]
    public void TheApisProduct_IsTheOperators_AndTheEvalsAddressNamesIt()
    {
        var products = new ConfigurationBuilder().AddJsonFile(FileOf("LouisAgent.CodingApi")).Build()
            .GetSection(ProductOptions.Section).Get<Dictionary<string, ProductOptions>>();
        var hosts = ProductHosts.Of(products);
        var coding = products?.GetValueOrDefault("coding");

        Assert.Multiple(() =>
        {
            Assert.That(hosts.ProductOf("127.0.0.1:5082"), Is.EqualTo("coding"));
            Assert.That(hosts.ProductOf("localhost:5081"), Is.EqualTo("coding"));
            Assert.That(coding?.Audience, Is.EqualTo(ProductAudience.Operator));
            Assert.That(coding?.Identity, Is.EqualTo(CodingIdentityName.LouisAgent.Wire()));
            Assert.That(coding?.Tenant, Is.EqualTo("operator"));
        });
    }

    /// <summary>A blank any coding program's file holds means none, read as if the key weren't there.</summary>
    [Test]
    public void ABlankInEachAppSettings_IsNone() =>
        Assert.Multiple(() =>
        {
            Assert.That(BlankSettings.Differences(WebApplication.CreateBuilder, CodingApiComposition.Compose,
                FileOf("LouisAgent.CodingApi")), Is.Empty);
            Assert.That(BlankSettings.Differences(ConsoleBuilder, CodingCliComposition.Compose,
                FileOf("LouisAgent.CodingCli")), Is.Empty);
            Assert.That(BlankSettings.Differences(ConsoleBuilder, CodingAcpComposition.Compose,
                FileOf("LouisAgent.CodingAcp")), Is.Empty);
            Assert.That(BlankSettings.Differences(ConsoleBuilder, CodingMcpComposition.Compose,
                FileOf("LouisAgent.CodingMcp")), Is.Empty);
        });

    /// <summary>Every choice a coding program binds is read by name and never as a number.</summary>
    [Test]
    public void EveryChoiceEachProgramBinds_IsReadByName() =>
        Assert.That(
            new[]
            {
                ComposedSections.Of(WebApplication.CreateBuilder(), CodingApiComposition.Compose),
                ComposedSections.Of(ConsoleBuilder(), CodingCliComposition.Compose),
                ComposedSections.Of(ConsoleBuilder(), CodingAcpComposition.Compose),
                ComposedSections.Of(ConsoleBuilder(), CodingMcpComposition.Compose)
            }.SelectMany(BoundChoices.WithoutTheirConverter), Is.Empty);

    /// <summary>
    /// The program's file holds what its composition binds on a builder of its own kind, and runs a profile it lists.
    /// </summary>
    private static void AssertMatches(string program, IHostApplicationBuilder builder,
        Action<LouisAgentBuilder> compose)
    {
        var sections = ComposedSections.Of(builder, compose);

        var (kept, rendered) = AppSettingsDefaults.Golden(FileOf(program), sections);

        Assert.Multiple(() =>
        {
            Assert.That(kept, Is.EqualTo(rendered));
            Assert.That(AppSettingsDefaults.RunsAListedProfile(kept), Is.True, "Llm:Profile names a listed profile");
            Assert.That(AppSettingsDefaults.ProfilesWithoutAnAlias(kept), Is.Empty, "every profile names its alias");
        });
    }

    /// <summary>
    /// A local run of any coding program, from its development file or a launch profile, sets only settings its
    /// appsettings.json names, so no profile passes a name the host no longer reads.
    /// </summary>
    [TestCase("LouisAgent.CodingApi")]
    [TestCase("LouisAgent.CodingCli")]
    [TestCase("LouisAgent.CodingAcp")]
    [TestCase("LouisAgent.CodingMcp")]
    public void ALocalRun_SetsOnlyTheSettingsTheFileNames(string program) =>
        Assert.That(UnknownSettings.In(FolderOf(program)), Is.Empty);

    /// <summary>
    /// Every coding program reads the developer's own secrets in a local run, from the one secrets store.
    /// </summary>
    [Test]
    public void EachProgram_ReadsTheDevelopersSecrets() =>
        Assert.That(
            new[]
            {
                typeof(CodingApiComposition), typeof(CodingCliComposition), typeof(CodingAcpComposition),
                typeof(CodingMcpComposition)
            }.Select(DeveloperSecrets.IdOf), Is.All.EqualTo(DeveloperSecrets.Id));

    /// <summary>
    /// Every place a coding program is deployed names its log folder, where its audit record is kept, since a host
    /// with neither that folder nor a sink of its program's own doesn't start.
    /// </summary>
    [TestCase("LouisAgent.CodingApi", "Docker")]
    [TestCase("LouisAgent.CodingApi", "Production")]
    [TestCase("LouisAgent.CodingCli", "Docker")]
    [TestCase("LouisAgent.CodingAcp", "Docker")]
    [TestCase("LouisAgent.CodingMcp", "Docker")]
    public void EachPlaceItIsDeployed_NamesItsLogFolder(string program, string environment)
    {
        using var file = JsonDocument.Parse(File.ReadAllText(FileOf(program, environment)));

        // A file with no Agent section names no folder.
        JsonElement agent = file.RootElement.TryGetProperty("Agent", out JsonElement section) ? section : default;
        string? folder = agent.ValueKind == JsonValueKind.Object && agent.TryGetProperty("LogDirectory", out var logs)
            ? logs.GetString()
            : null;
        Assert.That(folder, Is.Not.Null.And.Not.Empty);
    }

    /// <summary>
    /// In its container each coding program keeps its audit record at /audit, the volume's own mount, apart from the
    /// logs folder the runner can write.
    /// </summary>
    [TestCase("LouisAgent.CodingApi")]
    [TestCase("LouisAgent.CodingCli")]
    [TestCase("LouisAgent.CodingAcp")]
    [TestCase("LouisAgent.CodingMcp")]
    public void InItsContainer_TheAuditRecordIsAtAudit(string program) =>
        Assert.That(AuditFolderSetting.Of(FolderOf(program), "Docker"), Is.EqualTo("/audit"));

    /// <summary>
    /// A local run keeps its audit record in the coding family's folder beside the clone, which every coding program
    /// shares, a relative path read from the program's folder as the host reads it.
    /// </summary>
    [TestCase("LouisAgent.CodingApi")]
    [TestCase("LouisAgent.CodingCli")]
    [TestCase("LouisAgent.CodingAcp")]
    [TestCase("LouisAgent.CodingMcp")]
    public void ALocalRun_KeepsTheAuditRecordBesideTheClone(string program)
    {
        string folder = FolderOf(program);
        string beside = Path.Combine(Path.GetDirectoryName(TestPaths.RepoRoot)!, "louis-agent-audit", "coding");

        Assert.That(Path.GetFullPath(AuditFolderSetting.Of(folder, "Development")!, folder), Is.EqualTo(beside));
    }

    /// <summary>
    /// In every place it runs, each coding program keeps its audit record outside the workspace its agent's file tools
    /// reach, both named by its settings.
    /// </summary>
    [Test, Combinatorial]
    public void EveryPlace_KeepsTheAuditRecordOutsideTheWorkspace(
        [Values("LouisAgent.CodingApi", "LouisAgent.CodingCli", "LouisAgent.CodingAcp", "LouisAgent.CodingMcp")]
        string program,
        [Values("Development", "Docker")] string environment) =>
        Assert.That(AuditFolderSetting.IsOutsideTheWorkspace(FolderOf(program), environment), Is.True);

    /// <summary>
    /// The compose service that runs a coding program sets only settings its appsettings.json names, under their keys,
    /// and the platform's own names.
    /// </summary>
    [TestCase("mcp-server", "LouisAgent.CodingMcp")]
    [TestCase("acp-server", "LouisAgent.CodingAcp")]
    [TestCase("api", "LouisAgent.CodingApi")]
    [TestCase("local-agent", "LouisAgent.CodingCli")]
    public void ItsComposeService_SetsOnlyTheSettingsTheFileNames(string service, string program)
    {
        var given = ContainerSettings.OfComposeService(
            Path.Combine(TestPaths.RepoRoot, "demos/louis-agent/docker/docker-compose.yml"), service);

        Assert.Multiple(() =>
        {
            Assert.That(given, Is.Not.Empty, "the service's environment block was read");
            Assert.That(UnknownSettings.Among(FolderOf(program), given), Is.Empty);
        });
    }

    /// <summary>
    /// Each compose service reads its secrets from the file settings.ps1 writes from the user secrets, in the folder
    /// up.ps1 hands compose, and stops when either is missing; git ignores the old folder, so a file left there is
    /// never committed.
    /// </summary>
    [Test]
    public void TheStacksSecrets_AreTheFileItsScriptWrites_KeptOutOfGit()
    {
        string docker = Path.Combine(TestPaths.RepoRoot, "demos/louis-agent/docker");
        var compose = File.ReadAllLines(Path.Combine(docker, "docker-compose.yml")).Select(line => line.Trim())
            .ToArray();
        string script = File.ReadAllText(Path.Combine(docker, "settings.ps1"));
        const string secretsFile =
            "- path: ${STACK_SECRETS_FOLDER:?start the stack with pwsh demos/louis-agent/docker/up.ps1}/secrets.env";
        var reading = compose.Select((line, at) => (line, at)).Where(pair => pair.line == secretsFile).ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(reading, Has.Length.EqualTo(4), "each service");
            Assert.That(reading.Select(pair => compose[pair.at + 1]), Is.All.EqualTo("required: true"),
                "a missing file stops compose");
            Assert.That(NamesSpelledTwoWays(script), Is.Empty, "a name set in two spellings is one variable");
            Assert.That(script, Does.Contain("$Target = Join-Path $SecretsFolder 'secrets.env'")
                .And.Contain($"$Store = '{DeveloperSecrets.Id}'"));
            Assert.That(File.ReadAllLines(Path.Combine(TestPaths.RepoRoot, ".gitignore")),
                Does.Contain("/demos/louis-agent/secrets/"));
        });
    }

    /// <summary>
    /// No old secrets file stays in config/, which every container that mounts the repository can read: the ones the
    /// script used to write there go, by their exact names; any other file git doesn't hold, save the .env compose
    /// reads, stops it, named; and an import deletes the old file once every value in it is in the store.
    /// </summary>
    [Test]
    public void TheScript_LeavesNoOldSecretsFileInConfig()
    {
        string script = File.ReadAllText(Path.Combine(TestPaths.RepoRoot, "demos/louis-agent/docker/settings.ps1"));
        var lines = script.Split('\n').Select(line => line.Trim()).ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(lines, Does.Contain("$Written = @('secrets.env')"), "only what it once wrote is deleted");
            Assert.That(lines, Does.Contain("$MayStay = @('.env')"), "the one file git doesn't hold that may stay");
            Assert.That(script, Does.Contain("git -C $Config ls-files"), "what git holds may stay");
            Assert.That(script, Does.Not.Contain("*.env"), "no pattern deletes a file of the person's own");
            Assert.That(script, Does.Contain("Assert-KnownName $composeFile"),
                "the .env names only what compose reads");
            Assert.That(script, Does.Contain("if ($unknown.Count -eq 0) { Remove-Item $old }"));
        });
    }

    /// <summary>
    /// The stack's API asks itself as its peer self, as the triage manager asks its investigator, so the file the
    /// script writes sends that peer the API's own key, and only that peer.
    /// </summary>
    [Test]
    public void TheStacksApi_SendsItsSelfPeerItsOwnKey()
    {
        string docker = Path.Combine(TestPaths.RepoRoot, "demos/louis-agent/docker");
        var compose = File.ReadAllLines(Path.Combine(docker, "docker-compose.yml")).Select(line => line.Trim());
        string script = File.ReadAllText(Path.Combine(docker, "settings.ps1"));

        Assert.Multiple(() =>
        {
            Assert.That(compose.Any(line => line.StartsWith("Agent__AgentPeers__self:")), Is.True, "the self peer");
            Assert.That(script, Does.Contain("\"Agent__PeerKeys__self=$($secrets['Api:ApiKey'])\""));
            Assert.That(script, Does.Not.Contain("Agent__DefaultPeerApiKey"), "the API's key goes to itself alone");
        });
    }

    /// <summary>
    /// The stack's compose file sets no profile's model or thinking: each program runs the model and the effort its own
    /// settings name, and the shell names neither.
    /// </summary>
    [Test]
    public void TheStacksCompose_SetsNoProfilesModelOrThinking()
    {
        string docker = Path.Combine(TestPaths.RepoRoot, "demos/louis-agent/docker");
        var compose = File.ReadAllLines(Path.Combine(docker, "docker-compose.yml")).Select(line => line.Trim());

        var knobs = compose.Where(line => line.StartsWith("Llm__Profiles__")
                                          && (line.Contains("__Model:") || line.Contains("__Thinking:")));

        Assert.That(knobs, Is.Empty);
    }

    /// <summary>
    /// A local run has one owner of the skills, as the stack does: the API owns the live folder, outside the repository
    /// so no host's workspace reaches it, seeded from the demo's skills, and the terminal, Rider's and the MCP server's
    /// programs ask it at its own local address and name no skills folder, so none of them opens the seed or the live
    /// folder.
    /// </summary>
    [TestCase("LouisAgent.CodingCli")]
    [TestCase("LouisAgent.CodingAcp")]
    [TestCase("LouisAgent.CodingMcp")]
    public void ALocalRun_ReachesTheSkillsThroughTheApi_WhichAloneOwnsThem(string program)
    {
        var api = DevelopmentAgentSettings("LouisAgent.CodingApi");
        var other = DevelopmentAgentSettings(program);
        using var launch = JsonDocument.Parse(File.ReadAllText(
            Path.Combine(FolderOf("LouisAgent.CodingApi"), "Properties", "launchSettings.json")));
        string apiAddress = launch.RootElement.GetProperty("profiles").EnumerateObject().First().Value
            .GetProperty("applicationUrl").GetString()!;

        string live = Path.GetFullPath(Path.Combine(FolderOf("LouisAgent.CodingApi"),
            api.GetProperty("SkillsDirectory").GetString()!));

        Assert.Multiple(() =>
        {
            Assert.That(Path.GetRelativePath(TestPaths.RepoRoot, live), Does.StartWith(".."),
                "the live skills sit outside the repository, beyond every host's workspace");
            Assert.That(api.GetProperty("SkillsSeedDirectory").GetString(), Is.EqualTo("../../skills"));
            Assert.That(other.GetProperty("SkillAuthority").GetString(), Is.EqualTo($"{apiAddress}/"));
            Assert.That(other.TryGetProperty("SkillsDirectory", out _), Is.False);
        });
    }

    /// <summary>
    /// The names a script sets, each spelled one way: PowerShell reads <c>$Secrets</c> and <c>$secrets</c> as one, so
    /// two spellings of a name are one variable overwritten.
    /// </summary>
    private static IEnumerable<string> NamesSpelledTwoWays(string script) =>
        script.Split('\n').Select(line => line.Trim())
            .Where(line => line.StartsWith('$') && line.Contains(" = "))
            .Select(line => line[1..line.IndexOf(" = ", StringComparison.Ordinal)])
            .Distinct()
            .GroupBy(name => name, StringComparer.OrdinalIgnoreCase)
            .Where(spellings => spellings.Count() > 1)
            .Select(spellings => spellings.Key);

    /// <summary>The Agent section of a coding program's development file.</summary>
    private static JsonElement DevelopmentAgentSettings(string program)
    {
        using var file = JsonDocument.Parse(File.ReadAllText(FileOf(program, "Development")));
        return file.RootElement.GetProperty("Agent").Clone();
    }

    /// <summary>A coding program's folder.</summary>
    private static string FolderOf(string program) =>
        Path.Combine(TestPaths.RepoRoot, "demos/louis-agent/hosts", program);

    /// <summary>A coding program's committed appsettings.json.</summary>
    private static string FileOf(string program) => Path.Combine(FolderOf(program), "appsettings.json");

    /// <summary>A coding program's file for one environment, which sets only what that place changes.</summary>
    private static string FileOf(string program, string environment) =>
        Path.Combine(FolderOf(program), $"appsettings.{environment}.json");

    /// <summary>.NET's console host builder, as the terminal, Rider's and the MCP server's programs make it.</summary>
    private static HostApplicationBuilder ConsoleBuilder() =>
        Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder();
}
