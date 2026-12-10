using LouisAgent.SiteFramework.Layout;
using LouisAgent.Web.Budgets;
using LouisAgent.Web.Components.Areas;
using LouisAgent.Web.Docs;
using LouisAgent.Web.Docs.Contents;
using LouisAgent.Web.Evals;
using LouisAgent.Web.Evals.Public;
using LouisAgent.Web.Evals.Public.Runs;
using LouisAgent.Web.Evals.Public.Words;
using LouisAgent.Web.Evals.Public.Words.Parts;
using LouisAgent.Web.Framework;
using LouisAgent.Web.Places;
using LouisAgent.Web.Themes.Flat;

namespace LouisAgent.SiteFramework;

/// <summary>
/// What the framework's own site is made of: the flat theme alone, so the site always opens flat and the visitor picks
/// only light or dark, the framework's pages, an admin with the evals' pages behind the admin key, and the framework
/// Orbi's published run for every visitor.
/// </summary>
/// <remarks>
/// Composition Root (Seemann): the one place the site says which parts it uses. The browser's program, the host's
/// page list and the tests hand it to <c>AddSiteAreas</c>, so they all draw what the site draws.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0084-every-site-is-built-on-the-frameworks-web.md">ADR 0084: every site is built on the framework's web</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0120-nothing-is-hand-wired-from-the-framework.md">ADR 0120: nothing is hand-wired from the framework</seealso>
public static class FrameworkAreas
{
    /// <summary>The word the Overview's places sit under, as in <c>/overview/the-engine</c>.</summary>
    public const string Home = "overview";

    /// <summary>The framework's repository on GitHub, where the doc links and the footer's GitHub link go.</summary>
    public const string Repository = "bosbevk/louis-agent";

    /// <summary>The repository's page on GitHub.</summary>
    public const string RepositoryAddress = "https://github.com/" + Repository;

    /// <summary>The README's Licence section, the licence in plain words: the footer's Licence link.</summary>
    public const string LicenceAddress = RepositoryAddress + "#licence";

    /// <summary>
    /// Names the site's areas: flat, the framework's pages with Evals in the menu after Cost and evals, where their doc
    /// links lead, the repo on GitHub until the docs have a site of their own, the admin with the evals' pages, the
    /// framework Orbi's published run at <c>/evals</c> for every visitor, and every place on the pages with its own
    /// address, the Overview's under its home word.
    /// </summary>
    public static void Name(SiteAreasBuilder areas) =>
        areas.Flat().Framework(contents => contents.InsertAfter(CostAndEvals, EvalsInTheMenu))
            .Docs(DocsAddress.GitHub(Repository, "main"))
            .Admin(typeof(AdminLayout)).Evals().Budgets().PublicEvals(PublishedEval, EvalsSite)
            .Places(Home, typeof(App).Assembly);

    /// <summary>
    /// The eval whose run the site publishes at <c>/evals</c>: the framework Orbi's, the agent beside every page.
    /// </summary>
    private const string PublishedEval = "framework";

    /// <summary>The name every page's title ends with, the Evals page's too.</summary>
    private const string SiteName = "louis-agent";

    /// <summary>The site the Evals pages are titled by: its name, and the page's menu name, as every page here is.</summary>
    private static readonly PublicEvalsSite EvalsSite = new(SiteName, PublicEvalsWords.Words[PublicEvalsPart.Name]);

    /// <summary>The framework's page that tells of the evals, which the Evals page follows in the menu.</summary>
    private const string CostAndEvals = "/cost-and-evals";

    /// <summary>The Evals page's line in the menu, by the name the page gives itself.</summary>
    private static readonly DocsEntry EvalsInTheMenu =
        new(PublicEvalsWords.Words[PublicEvalsPart.Name], PublicRunAddresses.EvalsPage);
}
