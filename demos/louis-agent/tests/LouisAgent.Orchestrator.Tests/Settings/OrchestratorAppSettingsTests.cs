using System.Text.Json;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Testing;
using LouisAgent.Testing.Containers;
using LouisAgent.Testing.Settings;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Orchestrator.Tests.Settings;

/// <summary>
/// The orchestrator's appsettings.json names every setting it reads, each at its default: core's sections, bound as a
/// host's builder binds them, and its own <c>Orchestrator</c> section. Golden file: <c>LOUIS_UPDATE_GOLDEN=1</c> writes
/// it again, and its diff is the review.
/// </summary>
public class OrchestratorAppSettingsTests
{
    /// <summary>The orchestrator's program folder.</summary>
    private static readonly string Folder =
        Path.Combine(TestPaths.RepoRoot, "demos", "louis-agent", "hosts", "LouisAgent.Orchestrator");

    /// <summary>The file holds what the program binds, and runs a profile it lists.</summary>
    [Test]
    public void TheAppSettings_HoldEverySettingAtItsDefault()
    {
        var (kept, rendered) = AppSettingsDefaults.Golden(Path.Combine(Folder, "appsettings.json"), Bound());

        Assert.Multiple(() =>
        {
            Assert.That(kept, Is.EqualTo(rendered));
            Assert.That(AppSettingsDefaults.RunsAListedProfile(kept), Is.True, "Llm:Profile names a listed profile");
            Assert.That(AppSettingsDefaults.ProfilesWithoutAnAlias(kept), Is.Empty, "every profile names its alias");
        });
    }

    /// <summary>
    /// A local run, from its development file or its launch profile, sets only settings its appsettings.json names.
    /// </summary>
    [Test]
    public void ALocalRun_SetsOnlyTheSettingsTheFileNames() =>
        Assert.That(UnknownSettings.In(Folder), Is.Empty);

    /// <summary>Each launch profile names only the environment, so every setting is in a file a person reads.</summary>
    [Test]
    public void EachLaunchProfile_NamesOnlyTheEnvironment()
    {
        string launchSettings = Path.Combine(Folder, "Properties", "launchSettings.json");
        using var profiles = JsonDocument.Parse(File.ReadAllText(launchSettings));

        var named = profiles.RootElement.GetProperty("profiles").EnumerateObject()
            .Select(profile => profile.Value.GetProperty("environmentVariables").EnumerateObject()
                .Select(variable => variable.Name).ToList());

        Assert.That(named, Is.All.EqualTo(new[] { "DOTNET_ENVIRONMENT" }));
    }

    /// <summary>
    /// In its container the log folder, where its audit record is kept, is inside the state volume, which is root's
    /// and guarded, so it is kept across runs and out of the runner's reach.
    /// </summary>
    [Test]
    public void InItsContainer_TheLogFolder_IsInsideTheGuardedState()
    {
        using var docker = JsonDocument.Parse(File.ReadAllText(Path.Combine(Folder, "appsettings.Docker.json")));
        JsonElement settings = docker.RootElement;

        // A file with no log folder names none.
        string? logs = settings.GetProperty("Agent").TryGetProperty("LogDirectory", out JsonElement folder)
            ? folder.GetString()
            : null;
        string? state = settings.GetProperty("Orchestrator").GetProperty("StateDirectory").GetString();
        Assert.That(logs, Does.StartWith($"{state}/"));
    }

    /// <summary>
    /// In its container the orchestrator's workspace is the service's repository, and its audit record, in the state
    /// volume's logs, is outside it.
    /// </summary>
    [Test]
    public void InItsContainer_TheAuditRecordIsOutsideTheServiceRoot()
    {
        using var docker = JsonDocument.Parse(File.ReadAllText(Path.Combine(Folder, "appsettings.Docker.json")));
        string serviceRoot = docker.RootElement.GetProperty("Orchestrator").GetProperty("ServiceRoot").GetString()!;

        Assert.Multiple(() =>
        {
            Assert.That(serviceRoot, Is.EqualTo("/service"));
            Assert.That(AuditFolderSetting.IsOutside(Folder, "Docker", serviceRoot), Is.True);
        });
    }

    /// <summary>
    /// A local run keeps its audit record in its own folder beside the clone, read from the program's folder as the host
    /// reads it. The service's repository is given when it runs, so it is held outside the clone's own tree, where a
    /// service kept in this clone would be.
    /// </summary>
    [Test]
    public void ALocalRun_KeepsTheAuditRecordBesideTheCloneAndOutsideTheServiceRoot()
    {
        string beside = Path.Combine(Path.GetDirectoryName(TestPaths.RepoRoot)!, "louis-agent-audit", "orchestrator");

        Assert.Multiple(() =>
        {
            Assert.That(Path.GetFullPath(AuditFolderSetting.Of(Folder, "Development")!, Folder), Is.EqualTo(beside));
            Assert.That(AuditFolderSetting.IsOutside(Folder, "Development", TestPaths.RepoRoot), Is.True);
        });
    }

    /// <summary>The sections the program reads: core's, as its builder registration binds them, then its own.</summary>
    private static IEnumerable<BoundSection> Bound()
    {
        var services = new ServiceCollection();
        CoreSettingsBinding.Add(services);
        var own = new BoundSection(OrchestratorSettings.Section, typeof(OrchestratorSettings));
        return [.. Sections.BoundIn(services), own];
    }
}
