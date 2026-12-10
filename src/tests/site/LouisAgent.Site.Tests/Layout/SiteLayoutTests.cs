using LouisAgent.Site.Components.Landing;
using LouisAgent.Site.Content;
using LouisAgent.Site.Content.Now;
using LouisAgent.Site.Content.Now.Parts;
using LouisAgent.Web.Evals.Public.Words;
using LouisAgent.Web.Evals.Public.Words.Parts;
using LouisAgent.Web.Storage;
using LouisAgent.Web.Text;
using LouisAgent.Web.Usage;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using LouisAgent.Site.Layout;

namespace LouisAgent.Site.Tests.Layout;

/// <summary>
/// The site's frame leads everywhere the site goes: to every page of the menu, to the coding agent's chat at
/// <c>/chat</c> once it opens (closed today), and, in its corner, to the guide.
/// </summary>
public class SiteLayoutTests
{
    /// <summary>A context with what the guide in the corner asks for, over the stub API.</summary>
    private static BunitContext Context()
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var settings = new ChatSettings();
        var api = FixtureApi.Client(settings);
        ctx.Services.AddSingleton(settings);
        ctx.Services.AddSingleton(api);
        ctx.Services.AddSingleton(new CurrencyState(api, ctx.JSInterop.JSRuntime));
        ctx.Services.AddSingleton(new ChatText());
        return ctx;
    }

    /// <summary>
    /// The menu marks the page the visitor is on, and keeps it marked while they stay: its link, and only its, is the
    /// active one, in the menu's row or in a group's list, so the rail can draw it pressed.
    /// </summary>
    [TestCase("/contact", "Contact")]
    [TestCase("/work-with-us", "Work with us")]
    [TestCase("/demos", "All demos")]
    public void TheMenu_MarksThePageYouAreOn(string page, string link)
    {
        using var ctx = Context();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo(page);

        var cut = ctx.Render<SiteLayout>();
        var active = cut.FindAll(".site-nav a.active").Select(a => a.TextContent.Trim()).ToList();

        Assert.That(active, Is.EqualTo(new[] { link }));
    }

    /// <summary>
    /// Every page's footer links to Louis's LinkedIn profile with LinkedIn's mark, after the rights line.
    /// </summary>
    [Test]
    public void TheFooter_LinksToLinkedIn()
    {
        using var ctx = Context();

        var cut = ctx.Render<SiteLayout>();

        var link = cut.Find(".site-footer a.footer-link");
        Assert.Multiple(() =>
        {
            Assert.That(link.GetAttribute("href"), Is.EqualTo("https://www.linkedin.com/in/louismarais86"));
            Assert.That(link.QuerySelector("svg[aria-label='LinkedIn']"), Is.Not.Null);
            Assert.That(link.TextContent.Trim(), Is.EqualTo("LinkedIn"));
        });
    }

    /// <summary>
    /// The settings hold only the look switches, behind the three-line button. There is no CV mark among them: the
    /// band that shows who builds the site leads to the CV instead.
    /// </summary>
    [Test]
    public void TheSettings_HoldOnlyTheLooks()
    {
        using var ctx = Context();

        var cut = ctx.Render<SiteLayout>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll(".site-settings-button"), Has.Count.EqualTo(1), "the three-line button stays");
            Assert.That(cut.FindAll(".site-settings a"), Is.Empty, "no CV mark, and no other link");
        });
    }

    /// <summary>The menu leads to each page, from every page.</summary>
    [TestCase("/demos")]
    [TestCase("/contact")]
    [TestCase("/work-with-us")]
    [TestCase("/")]
    [TestCase("/framework/theme")]
    [TestCase("/now")]
    [TestCase("/evals")]
    public void TheMenu_LeadsToThePage(string address)
    {
        using var ctx = Context();

        var cut = ctx.Render<SiteLayout>();

        Assert.That(cut.FindAll($".site-nav a[href='{address}']"), Has.Count.EqualTo(1));
    }

    /// <summary>
    /// The menu leads with what the site sells: Demos, Theme and Contact, with no Pricing, no What we build, and no
    /// framework group, since the framework's pages have a site of their own; a link of its own leads there instead,
    /// between Demos and Theme. Home comes first, since the name alone isn't seen as a way home. Evals, how the agent
    /// is tested, follows the theme, among what a visitor looks at. Work with us stands before Contact, the page
    /// before the step it ends on. What's new, the work going on behind the site, closes what a visitor looks at,
    /// before what they do.
    /// </summary>
    [Test]
    public void TheMenu_LeadsWithWhatWeSell()
    {
        using var ctx = Context();

        var cut = ctx.Render<SiteLayout>();

        var items = cut.Find(".site-nav").Children
            .Select(item => (item.QuerySelector(".site-drop-label") ?? item).TextContent.Trim());
        Assert.That(items, Is.EqualTo(new[]
        {
            "Home", "Demos", "Framework", "Theme", "Evals", "What's new", "Work with us", "Contact"
        }));
    }

    /// <summary>The menu's Evals is the public Evals page, by that page's own name.</summary>
    [Test]
    public void TheMenusEvals_IsTheEvalsPage_ByItsName()
    {
        using var ctx = Context();

        var cut = ctx.Render<SiteLayout>();

        var link = cut.Find(".site-nav a[href='/evals']");
        Assert.That(link.TextContent.Trim(), Is.EqualTo(PublicEvalsWords.Words[PublicEvalsPart.Name]));
    }

    /// <summary>
    /// The menu's Framework leads to the framework's own site, framework.louis-agent.dev, once and only there.
    /// </summary>
    [Test]
    public void TheMenusFramework_LeadsToTheFrameworksSite()
    {
        using var ctx = Context();

        var cut = ctx.Render<SiteLayout>();

        var links = cut.FindAll(".site-nav a[href='https://framework.louis-agent.dev']");
        Assert.That(links, Has.Count.EqualTo(1));
        Assert.That(links[0].TextContent.Trim(), Is.EqualTo("Framework"));
    }

    /// <summary>
    /// The Demos are shown in the menu, and nothing in the menu is hidden.
    /// </summary>
    [Test]
    public void TheDemosMenu_IsShown()
    {
        using var ctx = Context();

        var cut = ctx.Render<SiteLayout>();

        var shown = cut.Find(".site-nav").Children.Where(item => !item.HasAttribute("hidden"))
            .Select(item => (item.QuerySelector(".site-drop-label") ?? item).TextContent.Trim());
        Assert.That(shown, Is.EqualTo(new[]
        {
            "Home", "Demos", "Framework", "Theme", "Evals", "What's new", "Work with us", "Contact"
        }));
    }

    /// <summary>No page of the site answers at /what-we-build any more.</summary>
    [Test]
    public void NoPage_AnswersAtWhatWeBuild()
    {
        var routes = typeof(SiteLayout).Assembly.GetTypes()
            .SelectMany(type => type.GetCustomAttributes(typeof(RouteAttribute), false).Cast<RouteAttribute>())
            .Select(route => route.Template);

        Assert.That(routes, Does.Not.Contain("/what-we-build"));
    }

    /// <summary>
    /// The header ends with the settings' three-line button, which opens the settings, and no ask button.
    /// </summary>
    [Test]
    public void TheHeader_EndsWithTheSettingsButton()
    {
        using var ctx = Context();

        var cut = ctx.Render<SiteLayout>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find(".site-header").LastElementChild!.ClassList, Does.Contain("site-settings-button"));
            Assert.That(cut.FindAll(".site-header a.btn"), Is.Empty);
        });
    }

    /// <summary>
    /// The slogan sits under the brand, and says what the site is to a business owner when the name doesn't.
    /// </summary>
    [Test]
    public void TheSlogan_SitsUnderTheBrand()
    {
        using var ctx = Context();

        var cut = ctx.Render<SiteLayout>();

        Assert.That(cut.Find(".site-brand .site-tagline").TextContent, Is.EqualTo("The website that answers."));
    }

    /// <summary>
    /// Every page's footer leads to the privacy page, so a visitor can find what happens to what they type
    /// from anywhere on the site.
    /// </summary>
    [Test]
    public void TheFooter_LeadsToThePrivacyPage()
    {
        using var ctx = Context();

        var cut = ctx.Render<SiteLayout>();

        var link = cut.FindAll(".site-footer a.footer-link").Single(found => found.GetAttribute("href") == "/privacy");
        Assert.That(link.TextContent.Trim(), Is.EqualTo("Privacy"));
    }

    /// <summary>
    /// Every page's footer leads to the trust page too, beside Privacy, so a business owner finds the technical
    /// facts from anywhere on the site.
    /// </summary>
    [Test]
    public void TheFooter_LeadsToTheTrustPage()
    {
        using var ctx = Context();

        var cut = ctx.Render<SiteLayout>();

        var links = cut.FindAll(".site-footer a.footer-link").Select(found => found.GetAttribute("href")).ToList();
        Assert.That(links, Does.Contain("/trust"));
        Assert.That(links.IndexOf("/trust"), Is.EqualTo(links.IndexOf("/privacy") + 1), "right after Privacy");
    }

    /// <summary>
    /// Every page's footer leads to the work going on behind the site, right after Trust, by the page's own name.
    /// </summary>
    [Test]
    public void TheFooter_LeadsToTheNowPage_BesideTrust()
    {
        using var ctx = Context();

        var cut = ctx.Render<SiteLayout>();

        var links = cut.FindAll(".site-footer a.footer-link").ToList();
        var hrefs = links.Select(found => found.GetAttribute("href")).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(hrefs, Does.Contain("/now"));
            Assert.That(hrefs.IndexOf("/now"), Is.EqualTo(hrefs.IndexOf("/trust") + 1), "right after Trust");
            Assert.That(links.Single(found => found.GetAttribute("href") == "/now").TextContent.Trim(),
                Is.EqualTo(NowPageWords.Words[NowPagePart.Name]));
        });
    }

    /// <summary>The footer carries the same slogan as the header, so the site says one thing.</summary>
    [Test]
    public void TheFooter_CarriesTheSlogan()
    {
        using var ctx = Context();

        var cut = ctx.Render<SiteLayout>();

        Assert.That(cut.Find(".site-footer").TextContent, Does.Contain("The website that answers."));
    }

    /// <summary>
    /// The brand is the name with the mark as its o, and a screen reader hears "louis-agent". The old
    /// mark's picture is gone from the name.
    /// </summary>
    [Test]
    public void TheBrand_IsTheNameWithTheMarkAsItsO()
    {
        using var ctx = Context();

        var cut = ctx.Render<SiteLayout>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find(".site-brand .wordmark .wordmark-name").TextContent, Is.EqualTo("louis-agent"));
            Assert.That(cut.Find(".site-brand .wordmark .wordmark-seen").TextContent, Is.EqualTo("luis-agent"));
            Assert.That(cut.FindAll(".site-brand img"), Is.Empty);
        });
    }

    /// <summary>Each of the site's three frames draws the name that way, the showroom's and the admin's too.</summary>
    [TestCase("SiteLayout")]
    [TestCase("ShowroomLayout")]
    [TestCase("AdminLayout")]
    public void EachFrame_DrawsTheNameWithTheMark(string layout)
    {
        string markup = File.ReadAllText(Path.Combine(TestPaths.RepoRoot,
            "src/site/LouisAgent.Site/Layout", $"{layout}.razor"));

        Assert.That(markup, Does.Contain("<Brand><Wordmark Before=\"l\" After=\"uis-agent\" /></Brand>"));
    }

    /// <summary>The footer's name is drawn the same way.</summary>
    [Test]
    public void TheFootersName_IsDrawnWithTheMark()
    {
        using var ctx = Context();

        var cut = ctx.Render<SiteLayout>();

        Assert.That(cut.Find(".site-footer .wordmark .wordmark-name").TextContent, Is.EqualTo("louis-agent"));
    }

    /// <summary>
    /// The demos are a menu of their own: the index and each demo, and no "Watch it work" beside the menu; never
    /// /chat, which stays closed to visitors.
    /// </summary>
    [Test]
    public void TheHeader_ListsTheDemos_InAMenu()
    {
        using var ctx = Context();

        var cut = ctx.Render<SiteLayout>();

        var demos = cut.FindAll(".site-nav .site-drop")
            .Single(menu => menu.QuerySelector(".site-drop-label")!.TextContent == "Demos");
        Assert.Multiple(() =>
        {
            Assert.That(demos.QuerySelectorAll("a").Select(a => a.GetAttribute("href")),
                Is.EqualTo(new[] { "/demos", "/guesthouse-demo", "/restaurant-demo", "/law-practice-demo" }));
            Assert.That(cut.Find(".site-header").TextContent, Does.Not.Contain("Watch it work"));
            Assert.That(cut.FindAll("a[href='/chat']"), Is.Empty);
        });
    }

    /// <summary>
    /// The guide stands on every page as the bar at its foot, the one the showroom has, the same guide
    /// everywhere: no tour button floats in the corner.
    /// </summary>
    [Test]
    public void TheCorner_HoldsTheGuide_AsTheBar()
    {
        using var ctx = Context();

        var cut = ctx.Render<SiteLayout>();

        Assert.That(cut.FindAll(".site-corner .chat-widget.is-bar .agent-bar"), Has.Count.EqualTo(1));
        Assert.That(cut.FindAll("button.widget-tour"), Is.Empty);
        Assert.That(cut.FindAll("button.widget-button"), Is.Empty);
    }
}
