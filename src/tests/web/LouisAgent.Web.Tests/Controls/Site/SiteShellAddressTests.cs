using LouisAgent.Web.Controls.Bands;
using LouisAgent.Web.Controls.Site;
using LouisAgent.Web.Controls.Site.Addresses;
using LouisAgent.Web.Scripts;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Tests.Controls.Site;

/// <summary>
/// The address bar follows the visitor only on a page whose places have addresses (ADR 0107). On a page the site's
/// addresses can't read, such as one whose route takes a parameter, the bar stays on the page's own address, and the
/// frame and the index both say so to their modules.
/// </summary>
public class SiteShellAddressTests
{
    /// <summary>A page of the site with fixed addresses, whose places have addresses of their own.</summary>
    private const string FixedPage = "/evals";

    /// <summary>A page drawn by a route with a parameter, which names no page the site's addresses know.</summary>
    private const string PageWithAParameter = "/evals/run/guide-pricing";

    /// <summary>
    /// On a page the addresses can't read, the frame gives its module no base, so nothing it does writes a place's
    /// address, and the index tells its module the bar doesn't follow.
    /// </summary>
    [Test]
    public void OnAPageTheAddressesCantRead_NeitherModuleWritesTheBar()
    {
        using var ctx = Context(out var frame, out var index);

        Render(ctx, PageWithAParameter);

        Assert.Multiple(() =>
        {
            Assert.That(Attached(frame).Arguments[0], Is.Null);
            Assert.That(Attached(index).Arguments.ElementAtOrDefault(1), Is.EqualTo(false));
        });
    }

    /// <summary>On a page with a fixed address, the frame gives its module the page's base, and the index follows.</summary>
    [Test]
    public void OnAFixedPage_BothModulesFollowThePlaces()
    {
        using var ctx = Context(out var frame, out var index);

        Render(ctx, FixedPage);

        Assert.Multiple(() =>
        {
            Assert.That(Attached(frame).Arguments[0], Is.EqualTo(FixedPage));
            Assert.That(Attached(index).Arguments.ElementAtOrDefault(1), Is.EqualTo(true));
        });
    }

    /// <summary>A site whose one fixed page is the Evals page, with the frame's module and the index's listened to.</summary>
    private static BunitContext Context(out BunitJSModuleInterop frame, out BunitJSModuleInterop index)
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton(new SiteAddresses("home", ["/", FixedPage]));
        frame = ctx.JSInterop.SetupModule(FrameworkScripts.SiteShell);
        index = ctx.JSInterop.SetupModule(FrameworkScripts.SectionIndex);
        return ctx;
    }

    /// <summary>The frame around a page of two bands, enough for an index, opened at this address.</summary>
    private static void Render(BunitContext ctx, string address)
    {
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo(address);
        RenderFragment page = builder =>
        {
            builder.OpenComponent<Band>(0);
            builder.AddComponentParameter(1, nameof(Band.Id), "rule");
            builder.AddComponentParameter(2, nameof(Band.Topic), "One rule");
            builder.CloseComponent();
            builder.OpenComponent<Band>(3);
            builder.AddComponentParameter(4, nameof(Band.Id), "contact");
            builder.AddComponentParameter(5, nameof(Band.Topic), "Contact");
            builder.CloseComponent();
        };

        ctx.Render<SiteShell>(parameters => parameters.Add(shell => shell.ChildContent, page));
    }

    /// <summary>The last time a module was asked to attach.</summary>
    private static JSRuntimeInvocation Attached(BunitJSModuleInterop module) =>
        module.Invocations.Last(call => call.Identifier == "attach");
}
