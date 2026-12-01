using LouisAgent.SiteApi;
using LouisAgent.Testing.Settings;
using Microsoft.AspNetCore.Builder;

namespace LouisAgent.Site.Tests.Host;

/// <summary>
/// The site's appsettings.json names every setting its host can be given, each at its default, from what its
/// composition binds. A golden: <c>LOUIS_UPDATE_GOLDEN=1</c> writes it again, and its diff is the review.
/// </summary>
public class SiteAppSettingsTests
{
    /// <summary>The file holds every section the composition binds, every setting at its default.</summary>
    [Test]
    public void TheAppSettings_HoldEverySettingAtItsDefault()
    {
        var sections = ComposedSections.Of(WebApplication.CreateBuilder(), SiteApiComposition.Compose);

        var (kept, rendered) = AppSettingsDefaults.Golden(
            Path.Combine(TestPaths.RepoRoot, "src/site/LouisAgent.SiteApi/appsettings.json"), sections);

        Assert.Multiple(() =>
        {
            Assert.That(kept, Is.EqualTo(rendered));
            Assert.That(AppSettingsDefaults.RunsAListedProfile(kept), Is.True, "Llm:Profile names a listed profile");
        });
    }
}
