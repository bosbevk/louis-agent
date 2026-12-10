using LouisAgent.Web.Components.Areas;
using LouisAgent.Web.Docs.Contents;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.SiteFramework.Tests.Pages;

/// <summary>
/// The framework Orbi's list of the site's pages names every page in the site's menu, since Orbi never opens a page
/// that isn't on its list: a page added to the menu and left off the list is one Orbi can't show.
/// </summary>
public class OrbiPageListTests
{
    /// <summary>Orbi's skill that lists the site's pages.</summary>
    private const string PageList =
        "src/site/LouisAgent.Identities.Framework/agents/louis-agent-framework/skills/site-pages/SKILL.md";

    /// <summary>Every page in the menu is a line of the list, by its address.</summary>
    [Test]
    public void OrbisList_NamesEveryPageInTheMenu()
    {
        string list = File.ReadAllText(Path.Combine(TestPaths.RepoRoot, PageList)).ReplaceLineEndings("\n");
        using var site = new ServiceCollection().AddSiteAreas(FrameworkAreas.Name).BuildServiceProvider();

        var missing = site.GetRequiredService<DocsContents>().Pages.Select(page => page.Address)
            .Where(address => !list.Contains($"\n- `{address}`", StringComparison.Ordinal));

        Assert.That(missing, Is.Empty);
    }
}
