using LouisAgent.Web.Components.Chat.Header.Menu;
using LouisAgent.Web.Components.Chat.Sidebar;
using LouisAgent.Web.Testing.Styles.Sheets;
using LouisAgent.Web.Tests.Components.Chat.Header;
using LouisAgent.Web.Text;
using LouisAgent.Web.Usage;
using LouisAgent.Web.Storage;
using LouisAgent.Web.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Tests.Components.Chat.Sidebar;

/// <summary>
/// The sidebar's own way to another home or company, at its foot above the settings, on every site with accounts and
/// only for somebody with more than one.
/// </summary>
public class SidebarSwitchTests
{
    [Test]
    public void WithSeveral_TheFootSaysWhereTheyAre_AndLeadsOn_AboveTheSettings()
    {
        var menu = FakeAccountMenu.InOneOfTwo("Wobbly Teapot House");
        menu.ShowsAdmin = true;
        using var ctx = Context(menu);

        var cut = Render(ctx);

        var foot = cut.Find(".side-footer").Children.ToList();
        Assert.Multiple(() =>
        {
            var line = cut.FindAll(".side-footer > .muted");
            Assert.That(line.Select(part => part.TextContent),
                Is.EqualTo(new[] { "You're using Wobbly Teapot House." }));
            Assert.That(line.SelectMany(part => part.ClassList), Does.Contain("text-break"));
            var link = cut.Find(".side-footer a[href=choose]");
            Assert.That(link.TextContent.Trim(), Is.EqualTo("Switch home or company"));
            Assert.That(link.QuerySelectorAll(".i-user"), Has.Count.EqualTo(1));
            Assert.That(cut.FindAll(".side-footer a.side-link").Select(way => way.GetAttribute("href")),
                Is.EqualTo(new[] { "choose", "admin" }));
            Assert.That(foot.Select(part => part.ClassList.First()),
                Is.EqualTo(new[] { "muted", "side-nav", "side-nav", "sidebar-settings" }));
        });
    }

    [TestCase(true, false, "Wobbly Teapot House", TestName = "WithOnlyOne_TheFootOffersNoSwitch")]
    [TestCase(true, false, null, TestName = "WithNone_TheFootOffersNoSwitch")]
    public void WithoutASecond_TheFootOffersNoSwitch(bool signedIn, bool several, string? tenant)
    {
        var menu = FakeAccountMenu.InOneOfTwo("Wobbly Teapot House");
        (menu.SignedIn, menu.HasSeveralTenants, menu.TenantName) = (signedIn, several, tenant);
        using var ctx = Context(menu);

        var cut = Render(ctx);

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("a[href=choose]"), Is.Empty);
            Assert.That(cut.FindAll(".side-footer > .muted"), Is.Empty);
        });
    }

    [Test]
    public void WithoutAccounts_TheFootOffersNoSwitch()
    {
        using var ctx = Context(menu: null);

        var cut = Render(ctx);

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("a[href=choose]"), Is.Empty);
            Assert.That(cut.FindAll(".side-footer > .muted"), Is.Empty);
        });
    }

    [Test]
    public void OnceTheirsAreRead_TheSwitchAppears()
    {
        var menu = FakeAccountMenu.InOneOfTwo("Wobbly Teapot House");
        menu.HasSeveralTenants = false;
        using var ctx = Context(menu);
        var cut = Render(ctx);

        menu.HasSeveralTenants = true;
        cut.InvokeAsync(menu.RaiseChanged);

        Assert.That(menu.Loaded, Is.True, "the sidebar asks for them itself");
        Assert.That(cut.FindAll(".side-footer a[href=choose]"), Has.Count.EqualTo(1));
    }

    /// <summary>A long name has no place to go but down, so it breaks rather than run past the sidebar.</summary>
    [Test]
    public void ALongName_Wraps_InTheSidebar() =>
        Assert.That(FoldedSheet.Read("src/web/LouisAgent.Web/Styles/web/layout/_panels.scss"),
            Does.Contain(".sidebar-label { padding-top: 14px; overflow-wrap: anywhere; }"));

    /// <summary>A long name in a menu's heading wraps too, and keeps the menu narrow.</summary>
    [Test]
    public void ALongName_Wraps_InTheMenu() =>
        Assert.That(FoldedSheet.Read("src/web/LouisAgent.Web/Controls/Shells/AppShell.razor.scss"),
            Does.Contain("max-width: 260px; white-space: normal; overflow-wrap: anywhere;"));

    private static BunitContext Context(IAccountMenu? menu)
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var api = FixtureApi.Client(new ChatSettings());
        ctx.Services.AddSingleton(new ChatText());
        ctx.Services.AddSingleton(new CurrencyState(api, ctx.JSInterop.JSRuntime));
        if (menu is not null) ctx.Services.AddSingleton(menu);
        return ctx;
    }

    private static IRenderedComponent<ChatSidebar> Render(BunitContext ctx) =>
        ctx.Render<ChatSidebar>(parameters => parameters.Add(sidebar => sidebar.Chats, []));
}
