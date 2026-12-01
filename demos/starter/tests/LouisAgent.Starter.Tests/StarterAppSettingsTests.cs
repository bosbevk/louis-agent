using LouisAgent.Starter.Api;
using LouisAgent.Testing.Settings;
using Microsoft.AspNetCore.Builder;

namespace LouisAgent.Starter.Tests;

/// <summary>
/// The starter's appsettings.json names every setting its host can be given, each at its default, from what its
/// composition binds. A golden: <c>LOUIS_UPDATE_GOLDEN=1</c> writes it again, and its diff is the review.
/// </summary>
public class StarterAppSettingsTests
{
    private static readonly string File =
        Path.Combine(TestPaths.RepoRoot, "demos/starter/hosts/LouisAgent.Starter.Api/appsettings.json");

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
        });
    }

    /// <summary>A blank the file holds means none: the host reads it as if the key weren't there.</summary>
    [Test]
    public void ABlankInTheAppSettings_IsNone() =>
        Assert.That(BlankSettings.Differences(WebApplication.CreateBuilder, StarterApiComposition.Compose, File),
            Is.Empty);
}
