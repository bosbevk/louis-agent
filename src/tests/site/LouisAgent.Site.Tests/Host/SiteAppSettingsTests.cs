using System.Text.Json;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.SiteApi;
using LouisAgent.Testing.Containers;
using LouisAgent.Testing.Secrets;
using LouisAgent.Testing.Settings;
using Microsoft.AspNetCore.Builder;

namespace LouisAgent.Site.Tests.Host;

/// <summary>
/// The site's appsettings.json names every setting its host can be given, each at its default, from what its
/// composition binds. A golden: <c>LOUIS_UPDATE_GOLDEN=1</c> writes it again, and its diff is the review.
/// </summary>
public class SiteAppSettingsTests
{
    /// <summary>The site's program.</summary>
    private static readonly string Folder = Path.Combine(TestPaths.RepoRoot, "src/site/LouisAgent.SiteApi");

    /// <summary>The site's committed appsettings.json.</summary>
    private static readonly string File = Path.Combine(Folder, "appsettings.json");

    /// <summary>
    /// A local run sets only settings the file names, so no profile passes a name the host no longer reads.
    /// </summary>
    [Test]
    public void ALocalRun_SetsOnlyTheSettingsTheFileNames() => Assert.That(UnknownSettings.In(Folder), Is.Empty);

    /// <summary>
    /// The site's containers, its compose service and its Azure app, are given only settings its appsettings.json
    /// names, under their keys, and the platform's own names.
    /// </summary>
    [Test]
    public void ItsContainers_AreGivenOnlyTheSettingsTheFileNames()
    {
        var compose = ContainerSettings.OfComposeService(
            Path.Combine(TestPaths.RepoRoot, "src/site/docker/docker-compose.yml"), "site");
        var azure = ContainerSettings.OfAppYaml(
            Path.Combine(TestPaths.RepoRoot, "src/site/deploy/azure/louis-agent-app.yaml"));

        Assert.Multiple(() =>
        {
            Assert.That((compose.Count, azure.Count), Is.Not.EqualTo((0, 0)), "the two were read");
            Assert.That(UnknownSettings.Among(Folder, compose.Concat(azure)), Is.Empty);
        });
    }

    /// <summary>
    /// Its Azure app's one peer is itself, so its agents send that peer alone the key its own API asks, from the same
    /// secret: without it, the guide's ask of a business's agent is refused.
    /// </summary>
    [Test]
    public void ItsAzureApp_SendsItsSelfPeerTheKeyItsApiAsks()
    {
        string yaml = Path.Combine(TestPaths.RepoRoot, "src/site/deploy/azure/louis-agent-app.yaml");
        var lines = System.IO.File.ReadAllLines(yaml).Select(line => line.Trim()).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(SecretOf(lines, "Agent__PeerKeys__self"),
                Is.Not.Null.And.EqualTo(SecretOf(lines, "Api__ApiKey")));
            Assert.That(SecretOf(lines, "Agent__DefaultPeerApiKey"), Is.Null, "no key for every peer");
        });
    }

    /// <summary>
    /// The secret a yaml's setting is given, the line under its name; none when the yaml doesn't set it.
    /// </summary>
    private static string? SecretOf(List<string> lines, string name)
    {
        int at = lines.IndexOf($"- name: {name}");
        return at < 0 || at + 1 >= lines.Count ? null : lines[at + 1];
    }

    /// <summary>
    /// A local run reads the developer's secrets from the site's own store, which also holds what its release puts in
    /// the vault, since its keys are not the framework site's.
    /// </summary>
    [Test]
    public void TheProgram_ReadsSecretsOfItsOwn() =>
        Assert.That(DeveloperSecrets.IdOf(typeof(SiteApiComposition)), Is.EqualTo("louis-agent-site"));

    /// <summary>The file holds every section the composition binds, every setting at its default.</summary>
    [Test]
    public void TheAppSettings_HoldEverySettingAtItsDefault()
    {
        var sections = ComposedSections.Of(WebApplication.CreateBuilder(), SiteApiComposition.Compose);

        var (kept, rendered) = AppSettingsDefaults.Golden(File, sections);

        Assert.Multiple(() =>
        {
            Assert.That(kept, Is.EqualTo(rendered));
            Assert.That(AppSettingsDefaults.RunsAListedProfile(kept), Is.True, "Llm:Profile names a listed profile");
            Assert.That(AppSettingsDefaults.ProfilesWithoutAnAlias(kept), Is.Empty, "every profile names its alias");
        });
    }

    /// <summary>
    /// The file lists a sonnet profile on Anthropic's Sonnet at low effort, the model the site's sonnet runs, with no key
    /// in the repository.
    /// </summary>
    [Test]
    public void TheAppSettings_ListSonnetAtLow()
    {
        using var settings = JsonDocument.Parse(System.IO.File.ReadAllText(File),
            new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip });
        var profiles = settings.RootElement.GetProperty("Llm").GetProperty("Profiles");
        var sonnet = profiles.TryGetProperty("sonnet", out var listed) ? listed : default;

        Assert.Multiple(() =>
        {
            Assert.That(ValueOf(sonnet, "Provider"), Is.EqualTo("anthropic"));
            Assert.That(ValueOf(sonnet, "Model"), Is.EqualTo("claude-sonnet-5-5"));
            Assert.That(ValueOf(sonnet, "Alias"), Is.EqualTo("sonnet"));
            Assert.That(ValueOf(sonnet, "Thinking"), Is.EqualTo("low"));
        });
    }

    /// <summary>A string setting of a profile, or none when the profile doesn't list it.</summary>
    private static string? ValueOf(JsonElement profile, string name) =>
        profile.ValueKind == JsonValueKind.Object && profile.TryGetProperty(name, out var value)
            ? value.GetString()
            : null;

    /// <summary>
    /// Every profile the file lists can be run, its provider composed by the host: Anthropic's for the site, Ollama's
    /// for a local model.
    /// </summary>
    [Test]
    public void EveryProfile_NamesAProviderTheHostComposes()
    {
        var agent = new LouisAgentBuilder();
        SiteApiComposition.Compose(agent);

        var composed = agent.BuildServices().Providers?.Select(provider => provider.Name) ?? [];
        var listed = AppSettingsDefaults.ListedProviders(System.IO.File.ReadAllText(File)).Distinct();

        Assert.Multiple(() =>
        {
            Assert.That(listed, Does.Contain("ollama"), "a local model has its own profile");
            Assert.That(listed, Is.SubsetOf(composed));
        });
    }

    /// <summary>
    /// The review copy runs the profile the shell names in LLM_PROFILE, Anthropic's when it names none, and its ollama
    /// profile reaches the Ollama on the PC from inside the container.
    /// </summary>
    [Test]
    public void ItsContainer_RunsTheShellsProfile_AndReachesThePcsOllama()
    {
        string compose =
            System.IO.File.ReadAllText(Path.Combine(TestPaths.RepoRoot, "src/site/docker/docker-compose.yml"));
        string docker = System.IO.File.ReadAllText(Path.Combine(Folder, "appsettings.Docker.json"));

        Assert.Multiple(() =>
        {
            Assert.That(compose.Split('\n').Count(line => line.Trim() == "Llm__Profile: ${LLM_PROFILE:-anthropic}"),
                Is.EqualTo(2), "both sites");
            Assert.That(docker, Does.Contain("\"Endpoint\": \"http://host.docker.internal:11434\""));
        });
    }

    /// <summary>
    /// The sites' stack sets no profile's model or thinking: each API runs the model and the effort its own settings
    /// name, and the shell names neither. A session or an eval run names the pair it plays on.
    /// </summary>
    [Test]
    public void TheSitesCompose_SetsNoProfilesModelOrThinking()
    {
        string file = Path.Combine(TestPaths.RepoRoot, "src/site/docker/docker-compose.yml");
        var compose = System.IO.File.ReadAllLines(file).Select(line => line.Trim());

        var knobs = compose.Where(line => line.StartsWith("Llm__Profiles__")
                                          && (line.Contains("__Model:") || line.Contains("__Thinking:")));

        Assert.That(knobs, Is.Empty);
    }

    /// <summary>Every choice the site binds is read by name and never as a number.</summary>
    [Test]
    public void EveryChoiceTheSiteBinds_IsReadByName() =>
        Assert.That(BoundChoices.WithoutTheirConverter(
            ComposedSections.Of(WebApplication.CreateBuilder(), SiteApiComposition.Compose)), Is.Empty);

    /// <summary>A blank the file holds means none: the host reads it as if the key weren't there.</summary>
    [Test]
    public void ABlankInTheAppSettings_IsNone() =>
        Assert.That(BlankSettings.Differences(WebApplication.CreateBuilder, SiteApiComposition.Compose, File),
            Is.Empty);

    /// <summary>In its container the site keeps its audit record at /audit, its volume's own mount.</summary>
    [Test]
    public void InItsContainer_TheAuditRecordIsAtAudit() =>
        Assert.That(AuditFolderSetting.Of(Folder, "Docker"), Is.EqualTo("/audit"));

    /// <summary>
    /// Run on the PC, the site keeps its audit record in its family's folder beside the clone, a relative path read
    /// from the program's folder as the host reads it.
    /// </summary>
    [Test]
    public void ALocalRun_KeepsTheAuditRecordBesideTheClone()
    {
        string beside = Path.Combine(Path.GetDirectoryName(TestPaths.RepoRoot)!, "louis-agent-audit", "site");

        Assert.That(Path.GetFullPath(AuditFolderSetting.Of(Folder, "Development")!, Folder), Is.EqualTo(beside));
    }

    /// <summary>
    /// Run on the PC, the site names its workspace and keeps its audit record outside it. Its container names no
    /// workspace, so there the audit record's own volume is all the settings can show.
    /// </summary>
    [Test]
    public void ALocalRun_KeepsTheAuditRecordOutsideTheWorkspace() =>
        Assert.That(AuditFolderSetting.IsOutsideTheWorkspace(Folder, "Development"), Is.True);
}
