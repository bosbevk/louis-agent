using LouisAgent.Choices;
using LouisAgent.Identities.Guide;
using LouisAgent.Site.Admin;
using LouisAgent.Web.Budgets;
using LouisAgent.Web.Evals;
using LouisAgent.Web.Evals.Public;
using LouisAgent.Web.Evals.Public.Words;
using LouisAgent.Web.Evals.Public.Words.Parts;
using LouisAgent.Site.Components.Showroom;
using LouisAgent.Site.Layout;
using LouisAgent.Web.Components.Areas;
using LouisAgent.Web.Components.Areas.Focuses;
using LouisAgent.Web.Controls.Widget.Bar.Opening;
using LouisAgent.Web.Places;
using LouisAgent.Web.Themes.AfterHours;
using LouisAgent.Web.Themes.Flat;
using LouisAgent.Web.Themes.Glass;

namespace LouisAgent.Site;

/// <summary>
/// What louis-agent.dev is made of: its showroom, with the site's own demos, the part of the site each page is, what
/// its guide offers to be asked as the showroom's bar, that bar opening under the pointer, and its admin with the
/// overview counting the guide's leads and the site's own Resume area, where Louis edits his CV, named through the
/// framework's builder, every place on its pages with an address of its own (ADR 0107), and the guide's published run
/// at <c>/evals</c> for every visitor; the guide in its corner runs on the chat's plumbing, which every site gets.
/// It offers the framework's three themes, After hours first, so After hours is what a first visit gets, then glass,
/// then flat, which a visitor picks on the switch; and its style follows the visitor's clock until they pick one,
/// night in the evening and dusk by day.
/// </summary>
/// <remarks>
/// Composition Root (Seemann): the one place the site says which parts it uses. The program hands it to
/// <c>AddSiteAreas</c>, and the site's tests hand it the same, so they draw what the site draws.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0084-every-site-is-built-on-the-frameworks-web.md">ADR 0084: every site is built on the framework's web</seealso>
public static class LouisAgentDevAreas
{
    /// <summary>
    /// Names the site's areas: the showroom, the rail and the covers drawn from its demos, and the part of the site
    /// each page is, which tells the guide how to lead.
    /// </summary>
    public static void Name(SiteAreasBuilder areas) => areas.Showroom(SiteDemos.All).Focuses(Focuses)
        .Suggestions(GuideSuggestions).BarOpens(BarOpens.Hover)
        .Admin(typeof(AdminLayout)).Overview(count => count.Tool(LeadTool, "leads")).Add(ResumeArea.Area).Evals()
        .Budgets().PublicEvals(PublishedEval, EvalsSite).Places(Home, typeof(App).Assembly).AfterHours().Glass().Flat()
        .StyleByClock();

    /// <summary>The eval whose run the site publishes at <c>/evals</c>: the guide's, the agent every visitor meets.</summary>
    private const string PublishedEval = "guide";

    /// <summary>The name every page's title ends with, the Evals page's too.</summary>
    private const string SiteName = "louis-agent";

    /// <summary>
    /// The site the Evals pages are titled by: its name, and the page named for what a visitor learns there, as every
    /// page here is named for what the visitor gets.
    /// </summary>
    private static readonly PublicEvalsSite EvalsSite =
        new(SiteName, PublicEvalsWords.Words[PublicEvalsPart.NameInPlainWords]);

    /// <summary>The word the landing's places sit under, as in <c>/home/welcome</c>.</summary>
    public const string Home = "home";

    /// <summary>
    /// What the guide's bar offers to be asked, as chips, the first the one suggested, the last a way into the
    /// framework. The same four stand on the showroom's start and on every
    /// demo's page, so the walk is of "this page", which is true on each of them.
    /// </summary>
    private static readonly string[] GuideSuggestions =
    [
        "Walk me through this page", "Which demo is like my business?", "How do I get one?",
        "Tell me about the framework"
    ];

    /// <summary>The tool the guide sends a lead with, which the admin's overview counts as leads.</summary>
    private const string LeadTool = "SendLead";

    /// <summary>
    /// The guide sells on every page, the framework's included, and guides through the showroom and every demo.
    /// </summary>
    private static void Focuses(SiteFocusesBuilder focuses)
    {
        focuses.Default(GuideFocus.Selling.Wire())
            .Under("/demos", GuideFocus.Demos.Wire());
        foreach (var demo in SiteDemos.All.All) focuses.Under(demo.Address, GuideFocus.Demos.Wire());
    }
}
