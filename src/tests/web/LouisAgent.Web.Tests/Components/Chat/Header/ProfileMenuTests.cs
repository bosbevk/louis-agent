using LouisAgent.Web.Components.Chat.Header;
using LouisAgent.Web.Components.Chat.Header.Menu;
using LouisAgent.Web.Text;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Tests.Components.Chat.Header;

/// <summary>
/// The profile's menu over the seam (CL30): a guest on a site with accounts gets sign in and register; a signed-in
/// person gets their name, their profile and sign out; a site that registered nothing gets the guest's menu as it
/// always was.
/// </summary>
public class ProfileMenuTests
{
    [Test]
    public void WithNoAccountServices_ItIsTheGuestsMenu_AsBefore()
    {
        using var ctx = new BunitContext();
        ctx.Services.AddSingleton(new ChatText());

        var cut = ctx.Render<ProfileMenu>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find(".menu-text-words > span").TextContent, Is.EqualTo("Guest"));
            Assert.That(cut.FindAll("a[href=login]"), Is.Empty);
            Assert.That(cut.FindAll("button.dropdown-item").Select(b => b.TextContent.Trim()),
                Does.Contain("Profile").And.Contain("Sign out"));
        });
    }

    [Test]
    public void AGuest_OnASiteWithAccounts_GetsSignInAndRegister()
    {
        using var ctx = Context(new FakeAccountMenu { Enabled = true });

        var cut = ctx.Render<ProfileMenu>();

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.Find("a[href=login]").TextContent.Trim(), Is.EqualTo("Sign in"));
            Assert.That(cut.Find("a[href=register]").TextContent.Trim(), Is.EqualTo("Create an account"));
            Assert.That(cut.FindAll("button.dropdown-item").Select(b => b.TextContent.Trim()),
                Does.Not.Contain("Sign out"));
        });
    }

    [Test]
    public void ASignedInPerson_SeesTheirName_TheirProfile_AndSignsOutThroughTheSeam()
    {
        var menu = new FakeAccountMenu
        {
            Enabled = true,
            SignedIn = true,
            Name = "Ann",
            Email = "ann@x.test"
        };
        using var ctx = Context(menu);

        var cut = ctx.Render<ProfileMenu>();

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.Find(".profile-button").TextContent, Is.EqualTo("A"));
            Assert.That(cut.Find(".menu-text-words > span").TextContent, Is.EqualTo("Ann"));
            Assert.That(cut.Find(".menu-text-words small").TextContent, Is.EqualTo("ann@x.test"));
            Assert.That(cut.Find("a[href=profile]").TextContent.Trim(), Is.EqualTo("Profile"));
        });
        cut.FindAll("button.dropdown-item").Single(b => b.TextContent.Contains("Sign out")).Click();
        cut.WaitForAssertion(() => Assert.That(menu.SignedOut, Is.True));
        Assert.That(menu.Loaded, Is.True, "the menu asked who's here once it drew");
    }

    [Test]
    public void WhenWhoIsHereChanges_TheMenuDrawsAgain()
    {
        var menu = new FakeAccountMenu { Enabled = true };
        using var ctx = Context(menu);
        var cut = ctx.Render<ProfileMenu>();
        cut.WaitForElement("a[href=login]");

        menu.SignedIn = true;
        menu.Name = "Ann";
        menu.Email = "ann@x.test";
        cut.InvokeAsync(menu.RaiseChanged);

        cut.WaitForAssertion(() => Assert.That(cut.Find(".menu-text-words > span").TextContent, Is.EqualTo("Ann")));
    }

    /// <summary>With more than one, the menu names the one they are in and leads to the page that picks.</summary>
    [Test]
    public void WithSeveral_TheMenuNamesTheirs_AndLeadsToTheChooser()
    {
        using var ctx = Context(FakeAccountMenu.InOneOfTwo("Wobbly Teapot House"));

        var cut = ctx.Render<ProfileMenu>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll(".dropdown-header").Select(header => header.TextContent),
                Does.Contain("Wobbly Teapot House"));
            Assert.That(cut.FindAll("a[href=choose]").Select(link => link.TextContent.Trim()),
                Is.EqualTo(new[] { "Switch home or company" }));
        });
    }

    [Test]
    public void WithOnlyOne_TheMenuOffersNoSwitch()
    {
        var menu = FakeAccountMenu.InOneOfTwo("Wobbly Teapot House");
        menu.HasSeveralTenants = false;
        using var ctx = Context(menu);

        var cut = ctx.Render<ProfileMenu>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("a[href=choose]"), Is.Empty);
            Assert.That(cut.Markup, Does.Not.Contain("Wobbly Teapot House"));
        });
    }

    /// <summary>
    /// With accounts only whoever runs the host is shown the way to the admin, and nobody is while the API hasn't
    /// said who that is, which is also how a read that failed looks.
    /// </summary>
    [TestCase(true, false, 0)]
    [TestCase(true, true, 1)]
    [TestCase(false, false, 0)]
    public void Admin_ShowsToTheOperatorOnly(bool hasAccounts, bool isOperator, int links)
    {
        var menu = new FakeAccountMenu
        {
            Enabled = hasAccounts,
            SignedIn = isOperator,
            Name = "Ann",
            Email = "ann@x.test",
            ShowsAdmin = isOperator
        };
        using var ctx = Context(menu);

        var cut = ctx.Render<ProfileMenu>();

        Assert.That(cut.FindAll("a[href=admin]"), Has.Count.EqualTo(links));
    }

    [Test]
    public void WithoutAccounts_AdminStays()
    {
        using var ctx = new BunitContext();
        ctx.Services.AddSingleton(new ChatText());

        var cut = ctx.Render<ProfileMenu>();

        Assert.That(cut.FindAll("a[href=admin]"), Has.Count.EqualTo(1));
    }

    private static BunitContext Context(IAccountMenu menu)
    {
        var ctx = new BunitContext();
        ctx.Services.AddSingleton(new ChatText());
        ctx.Services.AddSingleton(menu);
        return ctx;
    }
}
