using System.Reflection;
using LouisAgent.SiteApi;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Site.Tests.Host;

/// <summary>
/// A page that gave way to another (the doctor's practice's demo to the guesthouse's, F127.1) still answers an old
/// address, from a bookmark or a search result, with where its place is now.
/// </summary>
public class MovedPagesTests
{
    /// <summary>An old address leads to its new one, with its section and its page of a section kept.</summary>
    [TestCase("/doctors-practice-demo", "/guesthouse-demo")]
    [TestCase("/doctors-practice-demo/booking", "/guesthouse-demo/booking")]
    [TestCase("/Pricing/", "/contact")]
    public void AnOldAddress_LeadsToItsNewOne(string old, string now) =>
        Assert.That(MovedPages.Where(old), Is.EqualTo(now));

    /// <summary>An address that never moved, or only starts like one that did, stays where it is.</summary>
    [TestCase("/")]
    [TestCase("/contact")]
    [TestCase("/demos")]
    [TestCase("/proofs")]
    [TestCase("/framework/packs")]
    public void AnAddressThatNeverMoved_StaysWhereItIs(string address) =>
        Assert.That(MovedPages.Where(address), Is.Null);

    /// <summary>Every new address is a page of the site, so no old link leads nowhere.</summary>
    [Test]
    public void EveryNewAddress_IsAPage()
    {
        var pages = typeof(App).Assembly.GetTypes()
            .SelectMany(type => type.GetCustomAttributes<RouteAttribute>()).Select(route => route.Template).ToList();

        Assert.That(MovedPages.Moves.Values, Is.SubsetOf(pages));
    }

    /// <summary>
    /// The site's host sends the old addresses on before the pages answer: its moved pages are a pages part named
    /// before the site, and within the pages stage the order named is the order run (F140.2).
    /// </summary>
    [Test]
    public void TheProgram_MapsTheMovedPages()
    {
        string program = File.ReadAllText(Path.Combine(TestPaths.RepoRoot,
            "src/site/LouisAgent.SiteApi/SiteApiComposition.cs"));

        Assert.That(program.IndexOf(".Pages(app => app.MapMovedPages())", StringComparison.Ordinal),
            Is.GreaterThan(0).And.LessThan(program.IndexOf(".Site<LouisAgent.Site.App>(", StringComparison.Ordinal)));
    }
}
