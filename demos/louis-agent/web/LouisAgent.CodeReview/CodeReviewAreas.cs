using LouisAgent.Web.Budgets;
using LouisAgent.Web.Evals;
using LouisAgent.CodeReview.Layout;
using LouisAgent.Packs.Files.Web;
using LouisAgent.Packs.Git.Web;
using LouisAgent.Web.Accounts;
using LouisAgent.Web.Components.Areas;
using LouisAgent.Web.Themes.Flat;
using LouisAgent.Web.Themes.Glass;

namespace LouisAgent.CodeReview;

/// <summary>
/// What the code-review app is made of (F127.6): the chat portal, the admin portal with the git and files packs' own
/// views, the accounts' pages and its three themes, each named once through the framework's builder.
/// Glass is named first, so it is what a first visit gets; flat follows, then retro, the app's own (F151.5).
/// </summary>
/// <remarks>
/// Composition Root (Seemann): the one place the app says which parts it uses. The program hands it to
/// <c>AddSiteAreas</c>, and the app's tests hand it the same, so they draw what the app draws, not a copy of its
/// setup.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0084-every-site-is-built-on-the-frameworks-web.md">ADR 0084: every site is built on the framework's web</seealso>
public static class CodeReviewAreas
{
    /// <summary>
    /// Names the app's areas: a screen's Review button opens the chat with a draft, and the admin holds the overview,
    /// the packs' screens and the evals of the demo's agents (F126.5.3).
    /// </summary>
    public static void Name(SiteAreasBuilder areas) =>
        areas.Chat()
            .Admin(typeof(AdminLayout))
            .Overview()
            .Packs(PackViewsOf)
            .Evals()
            .Budgets()
            .Accounts(typeof(AccountLayout))
            .Glass()
            .Flat()
            .Retro();

    /// <summary>Which component draws each screen: the plain table, then the git and files packs' own.</summary>
    private static void PackViewsOf(LouisAgent.Web.Components.Packs.PackViews views)
    {
        GitWebViews.AddTo(views);
        FilesWebViews.AddTo(views);
    }
}
