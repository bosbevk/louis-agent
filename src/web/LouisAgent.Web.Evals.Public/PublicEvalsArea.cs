using LouisAgent.Api.Contracts.Site;
using LouisAgent.Web.Components.Areas;
using LouisAgent.Web.Evals.Public.Runs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LouisAgent.Web.Evals.Public;

/// <summary>
/// How a site shows one of its runs in public: one word among its areas, <c>.PublicEvals(eval, site)</c>, gives the
/// router this library's pages, and the services the reader of the run the site publishes for that eval, the public
/// addresses and the site, whose names the pages' titles are made of. A site that names none ships none; it needs no
/// admin, and brings none of the admin's pages.
/// </summary>
/// <remarks>
/// The repo's own area, as the admin's evals are (ADR 0084, ADR 0120). Its reader takes the site's files the
/// framework gives, from the web root on the server, or else asks the site's address in the browser, so no site
/// wires it.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0120-nothing-is-hand-wired-from-the-framework.md">ADR 0120: nothing is hand-wired from the framework</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0134-an-eval-is-one-file-of-conversations.md">ADR 0134: an eval is one file of conversations</seealso>
public static class PublicEvalsArea
{
    /// <summary>
    /// The public eval pages, showing the run the site publishes for <paramref name="eval"/>, their titles named by
    /// <paramref name="site"/> as the site's other pages' are.
    /// </summary>
    public static SiteAreasBuilder PublicEvals(this SiteAreasBuilder areas, string eval, PublicEvalsSite site) =>
        areas.Add(new SiteArea("public-evals", services =>
        {
            // The site's files the framework gives, as the server's prerender does from the web root; else, in the
            // browser, the site's own address.
            services.TryAddScoped(provider => new PublishedRun(
                provider.GetService<ISiteFiles>() ?? new SiteFilesOverHttp(provider.GetService<HttpClient>()), eval));
            services.TryAddSingleton<PublicRunAddresses>();
            services.TryAddSingleton(site);
        }, [PublicEvalsLibrary.Assembly]));
}
