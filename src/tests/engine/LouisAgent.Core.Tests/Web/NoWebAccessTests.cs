using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Web;

namespace LouisAgent.Core.Tests.Web;

/// <summary>
/// The web on a host with no web library keeps to the host's web limits: its fetcher reads nothing, but states the
/// page size the host set, as a real one would, so a web tool's description says the same with or without a web.
/// </summary>
public class NoWebAccessTests
{
    /// <summary>The fetcher it hands out states the host's page size: 1.5 MB set, today's 5 MB by default.</summary>
    [Test]
    public void ItsFetcher_StatesTheHostsPageSize()
    {
        var set = new NoWebAccess(new WebLimits { PageBytes = 1_572_864 });
        var today = new NoWebAccess(new WebLimits());

        var sizes = (set.NewFetcher().LargestPage.Text, today.NewFetcher().LargestPage.Text);

        Assert.That(sizes, Is.EqualTo(("1.5 MB", "5 MB")));
    }
}
