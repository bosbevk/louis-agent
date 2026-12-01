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
        });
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
}
