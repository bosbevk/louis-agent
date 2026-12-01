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
    /// <summary>The file holds every section the composition binds, every setting at its default.</summary>
    [Test]
    public void TheAppSettings_HoldEverySettingAtItsDefault()
    {
        var sections = ComposedSections.Of(WebApplication.CreateBuilder(), StarterApiComposition.Compose);

        var (kept, rendered) = AppSettingsDefaults.Golden(
            Path.Combine(TestPaths.RepoRoot, "demos/starter/hosts/LouisAgent.Starter.Api/appsettings.json"), sections);

        Assert.Multiple(() =>
        {
            Assert.That(kept, Is.EqualTo(rendered));
            Assert.That(AppSettingsDefaults.RunsAListedProfile(kept), Is.True, "Llm:Profile names a listed profile");
        });
    }
}
