using LouisAgent.Abstractions.Tenancy;
using LouisAgent.Starter.Api;
using LouisAgent.Testing.Containers;
using LouisAgent.Testing.Secrets;
using LouisAgent.Testing.Settings;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;

namespace LouisAgent.Starter.Tests;

/// <summary>
/// The starter's appsettings.json names every setting its host can be given, each at its default, from what its
/// composition binds. A golden: <c>LOUIS_UPDATE_GOLDEN=1</c> writes it again, and its diff is the review.
/// </summary>
public class StarterAppSettingsTests
{
    /// <summary>The starter's program.</summary>
    private static readonly string Folder =
        Path.Combine(TestPaths.RepoRoot, "demos/starter/hosts/LouisAgent.Starter.Api");

    /// <summary>The starter's committed appsettings.json.</summary>
    private static readonly string File = Path.Combine(Folder, "appsettings.json");

    /// <summary>
    /// A local run sets only settings the file names, so no profile passes a name the host no longer reads.
    /// </summary>
    [Test]
    public void ALocalRun_SetsOnlyTheSettingsTheFileNames() => Assert.That(UnknownSettings.In(Folder), Is.Empty);

    /// <summary>
    /// A local run reads the developer's own secrets from a store of the starter's own, so a site copied from it never
    /// reads this repository's keys.
    /// </summary>
    [Test]
    public void TheProgram_ReadsSecretsOfItsOwn() =>
        Assert.That(DeveloperSecrets.IdOf(typeof(StarterApiComposition)), Is.EqualTo("louis-agent-starter"));

    /// <summary>The file holds every section the composition binds, every setting at its default.</summary>
    [Test]
    public void TheAppSettings_HoldEverySettingAtItsDefault()
    {
        var sections = ComposedSections.Of(WebApplication.CreateBuilder(), StarterApiComposition.Compose);

        var (kept, rendered) = AppSettingsDefaults.Golden(File, sections);

        Assert.Multiple(() =>
        {
            Assert.That(kept, Is.EqualTo(rendered));
            Assert.That(AppSettingsDefaults.RunsAListedProfile(kept), Is.True, "Llm:Profile names a listed profile");
            Assert.That(AppSettingsDefaults.ProfilesWithoutAnAlias(kept), Is.Empty, "every profile names its alias");
        });
    }

    /// <summary>
    /// A local run keeps the starter's audit record in its family's folder beside the clone, a relative path read from
    /// the program's folder as the host reads it.
    /// </summary>
    [Test]
    public void ALocalRun_KeepsTheAuditRecordBesideTheClone()
    {
        string beside = Path.Combine(Path.GetDirectoryName(TestPaths.RepoRoot)!, "louis-agent-audit", "starter");

        Assert.That(Path.GetFullPath(AuditFolderSetting.Of(Folder, "Development")!, Folder), Is.EqualTo(beside));
    }

    /// <summary>A local run names its workspace and keeps its audit record outside it.</summary>
    [Test]
    public void ALocalRun_KeepsTheAuditRecordOutsideTheWorkspace() =>
        Assert.That(AuditFolderSetting.IsOutsideTheWorkspace(Folder, "Development"), Is.True);

    /// <summary>
    /// The starter is one product for customers with no toolsets, reached on this machine, whose new accounts join the
    /// tenant every account of its was in.
    /// </summary>
    [Test]
    public void TheStartersProduct_IsForCustomers_WithNoToolsets()
    {
        var products = new ConfigurationBuilder().AddJsonFile(File).Build()
            .GetSection(ProductOptions.Section).Get<Dictionary<string, ProductOptions>>();
        var hosts = ProductHosts.Of(products);
        var starter = products?.GetValueOrDefault("starter");

        Assert.Multiple(() =>
        {
            Assert.That(hosts.ProductOf("127.0.0.1:5101"), Is.EqualTo("starter"));
            Assert.That(hosts.ProductOf("localhost:5101"), Is.EqualTo("starter"));
            Assert.That(starter?.Audience, Is.EqualTo(ProductAudience.Customers));
            Assert.That(starter?.Toolsets, Is.Empty);
            Assert.That(starter?.OpenTenant, Is.EqualTo("site"));
        });
    }

    /// <summary>
    /// Beside it stands a product for whoever runs the host, at an address of its own on this machine, with a tenant
    /// nobody can register into. The settings name no operator until a person does.
    /// </summary>
    [Test]
    public void TheStartersSecondProduct_IsTheOperators()
    {
        var settings = new ConfigurationBuilder().AddJsonFile(File).Build();
        var products = settings.GetSection(ProductOptions.Section).Get<Dictionary<string, ProductOptions>>();
        var admin = products?.GetValueOrDefault("starter-admin");

        Assert.Multiple(() =>
        {
            Assert.That(products?.Keys, Is.EquivalentTo(new[] { "starter", "starter-admin" }));
            Assert.That(ProductHosts.Of(products).ProductOf("admin.localhost:5101"), Is.EqualTo("starter-admin"));
            Assert.That(admin?.Audience, Is.EqualTo(ProductAudience.Operator));
            Assert.That((admin?.Tenant, admin?.OpenTenant, admin?.Identity),
                Is.EqualTo(("operator", (string?)null, (string?)null)));
            Assert.That(admin?.Toolsets, Is.Empty);
            Assert.That(settings["Accounts:Operators"], Is.Empty);
        });
    }

    /// <summary>A blank the file holds means none: the host reads it as if the key weren't there.</summary>
    [Test]
    public void ABlankInTheAppSettings_IsNone() =>
        Assert.That(BlankSettings.Differences(WebApplication.CreateBuilder, StarterApiComposition.Compose, File),
            Is.Empty);
}
